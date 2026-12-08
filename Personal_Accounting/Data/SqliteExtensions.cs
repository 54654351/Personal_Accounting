using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Personal_Accounting.Data;

internal static class DbDate
{
    public const string DateFormat = "yyyy-MM-dd";
    public const string TimeFormat = "yyyy-MM-dd HH:mm:ss";

    public static string ToDbDate(this DateTime d) => d.ToString(DateFormat, CultureInfo.InvariantCulture);
    public static string ToDbTime(this DateTime d) => d.ToString(TimeFormat, CultureInfo.InvariantCulture);

    public static DateTime ParseDate(string s) =>
        DateTime.TryParseExact(s, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d2) ? d2 : DateTime.Today;

    public static DateTime ParseTime(string s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.Now;
}

internal static class SqliteExtensions
{
    public static async Task<int> ExecuteAsync(this SqliteConnection conn, string sql,
        params (string Name, object? Value)[] args) => await conn.ExecuteAsync(null, sql, args);

    public static async Task<int> ExecuteAsync(this SqliteConnection conn, SqliteTransaction? tx, string sql,
        params (string Name, object? Value)[] args)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<long> ScalarLongAsync(this SqliteConnection conn, string sql,
        params (string Name, object? Value)[] args) => await conn.ScalarLongAsync(null, sql, args);

    public static async Task<long> ScalarLongAsync(this SqliteConnection conn, SqliteTransaction? tx, string sql,
        params (string Name, object? Value)[] args)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        var result = await cmd.ExecuteScalarAsync();
        if (result is null || result is DBNull) return 0;
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    public static async Task<List<T>> QueryAsync<T>(this SqliteConnection conn, string sql,
        Func<SqliteDataReader, T> map, params (string Name, object? Value)[] args)
    {
        var list = new List<T>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(map(reader));
        return list;
    }

    public static string GetStringOrEmpty(this SqliteDataReader reader, string column)
    {
        var i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? "" : reader.GetString(i);
    }

    public static string GetStringOrEmpty(this SqliteDataReader reader, int index) =>
        reader.IsDBNull(index) ? "" : reader.GetString(index);
}
