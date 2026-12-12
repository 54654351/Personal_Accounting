using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;
using Personal_Accounting.Services;

namespace Personal_Accounting.Data;

/// <summary>SQLite 数据库入口：建表与首次播种</summary>
public sealed class AppDatabase
{
    private const string DbFileName = "sherry.db";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _dbPath;
    private bool _ready;

    public AppDatabase()
    {
        SQLitePCL.Batteries_V2.Init();
        _dbPath = Path.Combine(FileSystem.AppDataDirectory, DbFileName);
    }

    public string DatabasePath => _dbPath;

    public async Task<SqliteConnection> OpenAsync()
    {
        var conn = new SqliteConnection($"Data Source={_dbPath}");
        await conn.OpenAsync();
        // busy_timeout 是连接级设置，必须每次设置；journal_mode 是库级持久化设置，只在初始化时设一次。
        await conn.ExecuteAsync("PRAGMA busy_timeout=3000;");
        return conn;
    }

    public async Task EnsureInitializedAsync()
    {
        if (_ready) return;
        await _gate.WaitAsync();
        try
        {
            if (_ready) return;
            await using var conn = await OpenAsync();
            await conn.ExecuteAsync("PRAGMA journal_mode=WAL;");
            await CreateSchemaAsync(conn);
            await SeedAsync(conn);
            await BackfillChildIconsAsync(conn);
            await MigrateAccountGroupsAsync(conn);
            _ready = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static readonly string[] RequiredTables =
    {
        "Ledger", "Account", "Category", "Tag", "TxRecord", "TxTag", "Budget", "RecurringBill"
    };

    /// <summary>
    /// 用备份文件覆盖当前数据库：先校验备份完整性和表结构，自动留一份恢复前备份，
    /// 再清理连接池并替换文件。任何校验失败都不会改动现有数据。
    /// </summary>
    public async Task RestoreFromFileAsync(string backupPath, string? safetyDirectory = null, bool createSafetyBackup = true)
    {
        if (string.IsNullOrWhiteSpace(backupPath) || !File.Exists(backupPath))
            throw new FileNotFoundException("备份文件不存在，无法恢复。", backupPath);

        await ValidateBackupAsync(backupPath);

        await _gate.WaitAsync();
        try
        {
            if (createSafetyBackup)
            {
                // 恢复前自动留底，文件名使用统一前缀，便于在「备份文件管理」中找到。
                var dir = string.IsNullOrWhiteSpace(safetyDirectory)
                    ? Path.Combine(FileSystem.AppDataDirectory, "backups")
                    : safetyDirectory;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var safetyPath = Path.Combine(dir, $"sherry_backup_before_restore_{DateTime.Now:yyyyMMdd_HHmmss}.db");
                await using (var conn = await OpenAsync())
                    await conn.ExecuteAsync("PRAGMA wal_checkpoint(TRUNCATE);");
                if (File.Exists(_dbPath)) File.Copy(_dbPath, safetyPath, overwrite: true);
                AppDiagnostics.Log($"恢复前已自动备份：{safetyPath}");
            }

            // 必须清空连接池，否则旧连接仍指向被删除的文件。
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
            {
                var p = _dbPath + suffix;
                if (File.Exists(p)) File.Delete(p);
            }
            File.Copy(backupPath, _dbPath, overwrite: true);
            _ready = false;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static async Task ValidateBackupAsync(string path)
    {
        await using var conn = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        await conn.OpenAsync();

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA integrity_check";
            var result = await cmd.ExecuteScalarAsync() as string;
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"备份文件完整性校验未通过：{result ?? "无返回"}");
        }

        foreach (var table in RequiredTables)
        {
            var count = await conn.ScalarLongAsync(
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@n", ("@n", table));
            if (count == 0)
                throw new InvalidDataException($"备份文件缺少必要数据表「{table}」，已拒绝恢复。");
        }
    }

    private static async Task CreateSchemaAsync(SqliteConnection conn)
    {
        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS Ledger(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                IsDefault INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Account(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LedgerId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                ShortName TEXT,
                Kind INTEGER NOT NULL,
                SubType TEXT,
                Balance INTEGER NOT NULL DEFAULT 0,
                Principal INTEGER NOT NULL DEFAULT 0,
                SettledAmount INTEGER NOT NULL DEFAULT 0,
                Icon TEXT,
                DarkIcon TEXT,
                CardNo TEXT,
                GroupId INTEGER NOT NULL DEFAULT 0,
                CreditLimit INTEGER NOT NULL DEFAULT 0,
                Note TEXT,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IncludeInNetAssets INTEGER NOT NULL DEFAULT 1,
                IsHidden INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS AccountGroup(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LedgerId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Category(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                ParentId INTEGER NOT NULL DEFAULT 0,
                Icon TEXT,
                DarkIcon TEXT,
                Color TEXT,
                Type INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsPreset INTEGER NOT NULL DEFAULT 1,
                OnlyLedgerId INTEGER NOT NULL DEFAULT 0,
                IsFallback INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Tag(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Type INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS SmartKeyword(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Keywords TEXT NOT NULL,
                CategoryId INTEGER NOT NULL,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS TxRecord(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LedgerId INTEGER NOT NULL,
                Type INTEGER NOT NULL,
                Amount INTEGER NOT NULL,
                CategoryId INTEGER NOT NULL DEFAULT 0,
                AccountId INTEGER NOT NULL DEFAULT 0,
                ToAccountId INTEGER NOT NULL DEFAULT 0,
                OccurredAt TEXT NOT NULL,
                Note TEXT,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL,
                ExcludeFromIncome INTEGER NOT NULL DEFAULT 0,
                ExcludeFromBudget INTEGER NOT NULL DEFAULT 0,
                Currency TEXT NOT NULL DEFAULT '',
                OriginalAmount INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS TxTag(
                TxId INTEGER NOT NULL,
                TagId INTEGER NOT NULL,
                PRIMARY KEY(TxId, TagId)
            );

            CREATE TABLE IF NOT EXISTS Budget(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LedgerId INTEGER NOT NULL,
                Year INTEGER NOT NULL,
                Month INTEGER NOT NULL,
                Amount INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS RecurringBill(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LedgerId INTEGER NOT NULL,
                Type INTEGER NOT NULL DEFAULT 0,
                Kind INTEGER NOT NULL DEFAULT 0,
                RepeatMode INTEGER NOT NULL DEFAULT 1,
                Interval INTEGER NOT NULL DEFAULT 1,
                IntervalUnit INTEGER NOT NULL DEFAULT 0,
                EndMode INTEGER NOT NULL DEFAULT 0,
                EndDate TEXT,
                EndCount INTEGER,
                StartDate TEXT NOT NULL,
                BillTimeMode INTEGER NOT NULL DEFAULT 0,
                FixedHour INTEGER NOT NULL DEFAULT 9,
                FixedMinute INTEGER NOT NULL DEFAULT 0,
                CategoryId INTEGER NOT NULL DEFAULT 0,
                AccountId INTEGER NOT NULL DEFAULT 0,
                ToAccountId INTEGER NOT NULL DEFAULT 0,
                Amount INTEGER NOT NULL DEFAULT 0,
                Note TEXT,
                TagIds TEXT,
                IsReimbursable INTEGER NOT NULL DEFAULT 0,
                ExcludeFromIncome INTEGER NOT NULL DEFAULT 0,
                ExcludeFromBudget INTEGER NOT NULL DEFAULT 0,
                Enabled INTEGER NOT NULL DEFAULT 1,
                LastRunDate TEXT,
                GeneratedCount INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Tx_Ledger_Date ON TxRecord(LedgerId, OccurredAt);
            CREATE INDEX IF NOT EXISTS IX_Tx_Category ON TxRecord(CategoryId);
            CREATE INDEX IF NOT EXISTS IX_Category_Parent ON Category(ParentId);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_Budget_Unique ON Budget(LedgerId, Year, Month);
            """);

        // 兼容迁移：旧库缺少的新列在此补齐
        await EnsureColumnAsync(conn, "Account", "ShortName", "TEXT", "''");
        await EnsureColumnAsync(conn, "Account", "DarkIcon", "TEXT", "''");
        await EnsureColumnAsync(conn, "Account", "CardNo", "TEXT", "''");
        await EnsureColumnAsync(conn, "Account", "GroupId", "INTEGER NOT NULL", "0");
        await EnsureColumnAsync(conn, "Account", "CreditLimit", "INTEGER NOT NULL", "0");
        await EnsureColumnAsync(conn, "Category", "DarkIcon", "TEXT", "''");
        await EnsureColumnAsync(conn, "Category", "OnlyLedgerId", "INTEGER NOT NULL", "0");
        await EnsureColumnAsync(conn, "Category", "IsFallback", "INTEGER NOT NULL", "0");
        await EnsureColumnAsync(conn, "Tag", "Type", "INTEGER NOT NULL", "0");
        // 1.7.5：账单级「不计入收支 / 不计入预算」标记，旧库补列后默认 0（全部计入）
        await EnsureColumnAsync(conn, "TxRecord", "ExcludeFromIncome", "INTEGER NOT NULL", "0");
        await EnsureColumnAsync(conn, "TxRecord", "ExcludeFromBudget", "INTEGER NOT NULL", "0");
        // 1.11.0：离线多币种，记录原币种与原币金额（Amount 仍是折算后的人民币分）
        await EnsureColumnAsync(conn, "TxRecord", "Currency", "TEXT", "''");
        await EnsureColumnAsync(conn, "TxRecord", "OriginalAmount", "INTEGER NOT NULL", "0");

        // 旧库回填兜底分类标记：「其他支出 / 其他收入」（仅在尚未标记时执行一次）
        await conn.ExecuteAsync("""
            UPDATE Category SET IsFallback=1
            WHERE IsPreset=1 AND ParentId=0 AND Name LIKE '%其他%'
              AND NOT EXISTS (SELECT 1 FROM Category WHERE IsFallback=1 AND Type=Category.Type)
            """);
    }

    private static async Task EnsureColumnAsync(SqliteConnection conn, string table, string column, string type, string def)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({table})";
        var exists = false;
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var col = reader.GetString(1);
                if (string.Equals(col, column, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
            }
        }
        if (!exists)
            await conn.ExecuteAsync($"ALTER TABLE {table} ADD COLUMN {column} {type} DEFAULT {def}");
    }

    private static async Task SeedAsync(SqliteConnection conn)
    {
        var ledgerCount = await conn.ScalarLongAsync("SELECT COUNT(*) FROM Ledger");
        if (ledgerCount > 0) return;

        using var tx = conn.BeginTransaction();
        var now = DateTime.Now;

        await conn.ExecuteAsync(tx, "INSERT INTO Ledger(Name, IsDefault, CreatedAt) VALUES(@n, 1, @c)",
            ("@n", "日常账本"), ("@c", now.ToDbTime()));

        var order = 0;
        foreach (var (name, icon, color, children) in ExpenseSeed)
        {
            var parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Expense, order++);
            var childOrder = 0;
            foreach (var child in children)
                await InsertCategoryAsync(conn, tx, child.Name, parentId, child.Icon, color, TxType.Expense, childOrder++);
        }

        order = 0;
        foreach (var (name, icon, color, children) in IncomeSeed)
        {
            var parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Income, order++);
            var childOrder = 0;
            foreach (var child in children)
                await InsertCategoryAsync(conn, tx, child.Name, parentId, child.Icon, color, TxType.Income, childOrder++);
        }

        var accountSeed = new (string Name, AccountKind Kind, string Icon)[]
        {
            ("现金", AccountKind.Cash, "💵"),
            ("支付宝", AccountKind.Alipay, "🔷"),
            ("微信", AccountKind.WeChat, "💬"),
        };
        var sort = 0;
        foreach (var (name, kind, icon) in accountSeed)
        {
            await conn.ExecuteAsync(tx, """
                INSERT INTO Account(LedgerId, Name, Kind, SubType, Balance, Principal, SettledAmount, Icon, Note, SortOrder, IncludeInNetAssets, IsHidden, CreatedAt)
                VALUES(1, @n, @k, '', 0, 0, 0, @i, '', @o, 1, 0, @c)
                """,
                ("@n", name), ("@k", (int)kind), ("@i", icon), ("@o", sort++), ("@c", now.ToDbTime()));
        }

        await tx.CommitAsync();
    }

    private const string ChildIconMigratedKey = "seed_child_icon_v2";

    /// <summary>
    /// 一次性回填子分类专属默认图标：仅当预设子分类当前图标仍与其父分类相同时才替换，
    /// 用户手动改过图标的子分类不会被覆盖。执行后写标记，后续启动不再重复。
    /// </summary>
    private static async Task BackfillChildIconsAsync(SqliteConnection conn)
    {
        if (Preferences.Default.Get(ChildIconMigratedKey, false)) return;

        using var tx = conn.BeginTransaction();
        await BackfillSeedIconsAsync(conn, tx, ExpenseSeed, TxType.Expense);
        await BackfillSeedIconsAsync(conn, tx, IncomeSeed, TxType.Income);
        await tx.CommitAsync();
        Preferences.Default.Set(ChildIconMigratedKey, true);
    }

    private static async Task BackfillSeedIconsAsync(SqliteConnection conn, SqliteTransaction tx,
        (string Name, string Icon, string Color, (string Name, string Icon)[] Children)[] seed, TxType type)
    {
        foreach (var (name, icon, _, children) in seed)
        {
            foreach (var child in children)
            {
                await conn.ExecuteAsync(tx, """
                    UPDATE Category SET Icon=@newIcon
                    WHERE IsPreset=1 AND Type=@t AND Name=@cn AND Icon=@parentIcon
                      AND ParentId=(SELECT Id FROM Category
                                    WHERE IsPreset=1 AND Type=@t AND ParentId=0 AND Name=@pn LIMIT 1)
                    """,
                    ("@newIcon", child.Icon), ("@t", (int)type),
                    ("@cn", child.Name), ("@pn", name), ("@parentIcon", icon));
            }
        }
    }

    private const string AccountGroupMigratedKey = "account_group_v1";

    /// <summary>
    /// 一次性初始化账户分组：为每个账本补齐默认分组，并按账户类型回填分组。
    /// 旧版本 Account.IncludeInNetAssets 均为按类型自动置 0（没有用户开关），这里统一置 1，
    /// 实际是否计入由类型口径决定。
    /// </summary>
    private static async Task MigrateAccountGroupsAsync(SqliteConnection conn)
    {
        if (Preferences.Default.Get(AccountGroupMigratedKey, false)) return;

        using var tx = conn.BeginTransaction();

        var ledgers = new List<long>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT Id FROM Ledger";
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) ledgers.Add(reader.GetInt64(0));
        }

        var defaultGroups = new (string Name, int Sort)[]
        {
            ("资金账户", 0), ("信用账户", 1), ("投资理财", 2), ("债务", 3), ("其他", 4),
        };

        foreach (var ledgerId in ledgers)
        {
            var count = await conn.ScalarLongAsync(tx,
                "SELECT COUNT(*) FROM AccountGroup WHERE LedgerId=@l", ("@l", ledgerId));
            if (count > 0) continue;
            foreach (var (name, sort) in defaultGroups)
                await conn.ExecuteAsync(tx,
                    "INSERT INTO AccountGroup(LedgerId, Name, SortOrder) VALUES(@l, @n, @o)",
                    ("@l", ledgerId), ("@n", name), ("@o", sort));
        }

        await conn.ExecuteAsync(tx, """
            UPDATE Account SET GroupId = (
                SELECT g.Id FROM AccountGroup g
                WHERE g.LedgerId = Account.LedgerId
                  AND g.Name = CASE
                        WHEN Account.Kind IN (8) THEN '信用账户'
                        WHEN Account.Kind IN (4) THEN '投资理财'
                        WHEN Account.Kind IN (5) THEN '债务'
                        WHEN Account.Kind IN (6, 7) THEN '其他'
                        ELSE '资金账户' END
                LIMIT 1)
            WHERE GroupId = 0
            """);

        await conn.ExecuteAsync(tx, "UPDATE Account SET IncludeInNetAssets=1");

        await tx.CommitAsync();
        Preferences.Default.Set(AccountGroupMigratedKey, true);
    }

    private static async Task<long> InsertCategoryAsync(SqliteConnection conn, SqliteTransaction tx,
        string name, long parentId, string icon, string color, TxType type, int sortOrder)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO Category(Name, ParentId, Icon, DarkIcon, Color, Type, SortOrder, IsPreset, OnlyLedgerId, IsFallback)
            VALUES(@n, @p, @i, '', @c, @t, @o, 1, 0, @fb)
            """;
        cmd.Parameters.AddWithValue("@n", name);
        cmd.Parameters.AddWithValue("@p", parentId);
        cmd.Parameters.AddWithValue("@i", icon);
        cmd.Parameters.AddWithValue("@c", color);
        cmd.Parameters.AddWithValue("@t", (int)type);
        cmd.Parameters.AddWithValue("@o", sortOrder);
        cmd.Parameters.AddWithValue("@fb", name is "其他支出" or "其他收入" ? 1 : 0);
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync(tx, "SELECT last_insert_rowid()");
    }

    /// <summary>
    /// 补回缺失的系统预设分类（供 CategoryRepository.ResetPresetAsync 调用）。
    /// 以 (ParentId, Name) 判重，已存在的不重复插入，因此可安全地反复调用。
    /// </summary>
    internal static async Task SeedCategoriesOnlyAsync(SqliteConnection conn, SqliteTransaction tx)
    {
        var map = await LoadPresetIdMapAsync(conn, tx);

        var order = 0;
        foreach (var (name, icon, color, children) in ExpenseSeed)
        {
            long parentId;
            if (!map.TryGetValue((0L, name), out parentId))
            {
                parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Expense, order);
                map[(0L, name)] = parentId;
            }
            order++;

            var childOrder = 0;
            foreach (var child in children)
            {
                if (!map.ContainsKey((parentId, child.Name)))
                    await InsertCategoryAsync(conn, tx, child.Name, parentId, child.Icon, color, TxType.Expense, childOrder);
                childOrder++;
            }
        }

        order = 0;
        foreach (var (name, icon, color, children) in IncomeSeed)
        {
            long parentId;
            if (!map.TryGetValue((0L, name), out parentId))
            {
                parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Income, order);
                map[(0L, name)] = parentId;
            }
            order++;

            var childOrder = 0;
            foreach (var child in children)
            {
                if (!map.ContainsKey((parentId, child.Name)))
                    await InsertCategoryAsync(conn, tx, child.Name, parentId, child.Icon, color, TxType.Income, childOrder);
                childOrder++;
            }
        }
    }

    /// <summary>读取现有预设分类的 (ParentId, Name) → Id 映射</summary>
    private static async Task<Dictionary<(long, string), long>> LoadPresetIdMapAsync(
        SqliteConnection conn, SqliteTransaction tx)
    {
        var map = new Dictionary<(long, string), long>();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id, Name, ParentId FROM Category WHERE IsPreset=1";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            map[(reader.GetInt64(2), reader.GetString(1))] = reader.GetInt64(0);
        return map;
    }

    private static readonly (string Name, string Icon, string Color, (string Name, string Icon)[] Children)[] ExpenseSeed =
    {
        ("食品餐饮", "🍚", "#67B39F", new[]
        {
            ("早餐", "🥐"), ("午餐", "🍱"), ("晚餐", "🍲"),
            ("生鲜食品", "🥬"), ("零食饮料", "🍬"), ("外卖", "🛵"),
        }),
        ("交通出行", "🚕", "#5B9BD5", new[]
        {
            ("公交地铁", "🚌"), ("打车", "🚖"), ("加油", "⛽"),
            ("停车费", "🅿️"), ("火车飞机", "✈️"),
        }),
        ("购物消费", "🛍️", "#E5A45C", new[]
        {
            ("日用品", "🧺"), ("服饰鞋包", "👕"), ("数码电器", "💻"), ("美妆护肤", "💄"),
        }),
        ("居家生活", "🏠", "#8C7BD8", new[]
        {
            ("房租房贷", "🏘️"), ("水电燃气", "💡"), ("物业宽带", "🌐"), ("家居维修", "🔧"),
        }),
        ("休闲娱乐", "🎮", "#E57C9B", new[]
        {
            ("电影演出", "🎬"), ("旅游度假", "🏖️"), ("运动健身", "🏃"), ("游戏充值", "🕹️"),
        }),
        ("医疗健康", "🩺", "#4FB3A5", new[]
        {
            ("门诊", "🏥"), ("药品", "💊"), ("体检", "📋"), ("保险", "🛡️"),
        }),
        ("学习教育", "📚", "#F0A04B", new[]
        {
            ("书籍", "📖"), ("课程培训", "🎓"), ("考试报名", "📝"),
        }),
        ("人情往来", "🎁", "#D96C6C", new[]
        {
            ("红包礼金", "🧧"), ("请客送礼", "🍽️"), ("孝敬长辈", "👴"),
        }),
        ("通讯网络", "📱", "#6C9BE5", new[]
        {
            ("话费", "📞"), ("流量", "📶"), ("会员服务", "⭐"),
        }),
        ("宠物", "🐱", "#C58F5C", new[]
        {
            ("宠物食品", "🦴"), ("宠物医疗", "🩹"),
        }),
        ("其他支出", "🧾", "#9AA5A1", Array.Empty<(string, string)>()),
    };

    private static readonly (string Name, string Icon, string Color, (string Name, string Icon)[] Children)[] IncomeSeed =
    {
        ("工资收入", "💼", "#67B39F", new[]
        {
            ("基本工资", "💰"), ("加班费", "⏰"), ("绩效奖金", "🏆"),
        }),
        ("奖金补贴", "🎉", "#F0A04B", new[]
        {
            ("年终奖", "🎊"), ("节日补贴", "🧧"),
        }),
        ("理财收益", "📈", "#5B9BD5", new[]
        {
            ("利息", "🏦"), ("基金股票", "📊"),
        }),
        ("兼职副业", "🧾", "#8C7BD8", new[]
        {
            ("兼职", "🛠️"), ("稿费", "✍️"),
        }),
        ("红包收入", "🧧", "#D96C6C", Array.Empty<(string, string)>()),
        ("其他收入", "💵", "#9AA5A1", Array.Empty<(string, string)>()),
    };
}
