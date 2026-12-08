using Microsoft.Data.Sqlite;
using Personal_Accounting.Models;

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
        await conn.ExecuteAsync("PRAGMA busy_timeout=3000;");
        await conn.ExecuteAsync("PRAGMA journal_mode=WAL;");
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
            await CreateSchemaAsync(conn);
            await SeedAsync(conn);
            _ready = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>用备份文件覆盖当前数据库（先 checkpoint WAL，再替换文件，最后重置初始化标记）</summary>
    public async Task RestoreFromFileAsync(string backupPath)
    {
        await _gate.WaitAsync();
        try
        {
            await using (var conn = await OpenAsync())
                await conn.ExecuteAsync("PRAGMA wal_checkpoint(TRUNCATE);");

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
                Kind INTEGER NOT NULL,
                SubType TEXT,
                Balance INTEGER NOT NULL DEFAULT 0,
                Principal INTEGER NOT NULL DEFAULT 0,
                SettledAmount INTEGER NOT NULL DEFAULT 0,
                Icon TEXT,
                Note TEXT,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IncludeInNetAssets INTEGER NOT NULL DEFAULT 1,
                IsHidden INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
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
                OnlyLedgerId INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Tag(
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL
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
                UpdatedAt TEXT NOT NULL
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
        await EnsureColumnAsync(conn, "Category", "DarkIcon", "TEXT", "''");
        await EnsureColumnAsync(conn, "Category", "OnlyLedgerId", "INTEGER NOT NULL", "0");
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
                await InsertCategoryAsync(conn, tx, child, parentId, icon, color, TxType.Expense, childOrder++);
        }

        order = 0;
        foreach (var (name, icon, color, children) in IncomeSeed)
        {
            var parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Income, order++);
            var childOrder = 0;
            foreach (var child in children)
                await InsertCategoryAsync(conn, tx, child, parentId, icon, color, TxType.Income, childOrder++);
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

    private static async Task<long> InsertCategoryAsync(SqliteConnection conn, SqliteTransaction tx,
        string name, long parentId, string icon, string color, TxType type, int sortOrder)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO Category(Name, ParentId, Icon, DarkIcon, Color, Type, SortOrder, IsPreset, OnlyLedgerId)
            VALUES(@n, @p, @i, '', @c, @t, @o, 1, 0)
            """;
        cmd.Parameters.AddWithValue("@n", name);
        cmd.Parameters.AddWithValue("@p", parentId);
        cmd.Parameters.AddWithValue("@i", icon);
        cmd.Parameters.AddWithValue("@c", color);
        cmd.Parameters.AddWithValue("@t", (int)type);
        cmd.Parameters.AddWithValue("@o", sortOrder);
        await cmd.ExecuteNonQueryAsync();
        return await conn.ScalarLongAsync(tx, "SELECT last_insert_rowid()");
    }

    /// <summary>仅播种系统预设分类（供 CategoryRepository.ResetPresetAsync 调用）</summary>
    internal static async Task SeedCategoriesOnlyAsync(SqliteConnection conn, SqliteTransaction tx)
    {
        var order = 0;
        foreach (var (name, icon, color, children) in ExpenseSeed)
        {
            var parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Expense, order++);
            var childOrder = 0;
            foreach (var child in children)
                await InsertCategoryAsync(conn, tx, child, parentId, icon, color, TxType.Expense, childOrder++);
        }

        order = 0;
        foreach (var (name, icon, color, children) in IncomeSeed)
        {
            var parentId = await InsertCategoryAsync(conn, tx, name, 0, icon, color, TxType.Income, order++);
            var childOrder = 0;
            foreach (var child in children)
                await InsertCategoryAsync(conn, tx, child, parentId, icon, color, TxType.Income, childOrder++);
        }
    }

    private static readonly (string Name, string Icon, string Color, string[] Children)[] ExpenseSeed =
    {
        ("食品餐饮", "🍚", "#67B39F", new[] { "早餐", "午餐", "晚餐", "生鲜食品", "零食饮料", "外卖" }),
        ("交通出行", "🚕", "#5B9BD5", new[] { "公交地铁", "打车", "加油", "停车费", "火车飞机" }),
        ("购物消费", "🛍️", "#E5A45C", new[] { "日用品", "服饰鞋包", "数码电器", "美妆护肤" }),
        ("居家生活", "🏠", "#8C7BD8", new[] { "房租房贷", "水电燃气", "物业宽带", "家居维修" }),
        ("休闲娱乐", "🎮", "#E57C9B", new[] { "电影演出", "旅游度假", "运动健身", "游戏充值" }),
        ("医疗健康", "💊", "#4FB3A5", new[] { "门诊", "药品", "体检", "保险" }),
        ("学习教育", "📚", "#F0A04B", new[] { "书籍", "课程培训", "考试报名" }),
        ("人情往来", "🎁", "#D96C6C", new[] { "红包礼金", "请客送礼", "孝敬长辈" }),
        ("通讯网络", "📱", "#6C9BE5", new[] { "话费", "流量", "会员服务" }),
        ("宠物", "🐱", "#C58F5C", new[] { "宠物食品", "宠物医疗" }),
        ("其他支出", "🧾", "#9AA5A1", Array.Empty<string>()),
    };

    private static readonly (string Name, string Icon, string Color, string[] Children)[] IncomeSeed =
    {
        ("工资收入", "💼", "#67B39F", new[] { "基本工资", "加班费", "绩效奖金" }),
        ("奖金补贴", "🎉", "#F0A04B", new[] { "年终奖", "节日补贴" }),
        ("理财收益", "📈", "#5B9BD5", new[] { "利息", "基金股票" }),
        ("兼职副业", "🧾", "#8C7BD8", new[] { "兼职", "稿费" }),
        ("红包收入", "🧧", "#D96C6C", Array.Empty<string>()),
        ("其他收入", "💵", "#9AA5A1", Array.Empty<string>()),
    };
}
