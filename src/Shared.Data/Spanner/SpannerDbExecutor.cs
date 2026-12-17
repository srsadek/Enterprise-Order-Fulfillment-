using Google.Api.Gax;
using Google.Cloud.Spanner.Data;

namespace Shared.Data.Spanner;

public sealed class SpannerDbExecutor(string connectionString) : ISpannerDbExecutor
{
    private readonly SpannerConnectionStringBuilder _connectionStringBuilder = new(connectionString)
    {
        EmulatorDetection = EmulatorDetection.EmulatorOnly
    };

    public async Task<List<T>> QueryAsync<T>(string sql, Func<SpannerDataReader, T> map,
        SpannerParameterCollection? parameters = null, SpannerTransaction? transaction = null, CancellationToken ct = default)
    {
        if (transaction is not null)
        {
            var txConn = (SpannerConnection)transaction.Connection!;
            using var txCmd = txConn.CreateSelectCommand(sql, parameters);
            txCmd.Transaction = transaction;
            return await ReadAllAsync(txCmd, map, ct);
        }

        await using var conn = new SpannerConnection(_connectionStringBuilder);
        using var cmd = conn.CreateSelectCommand(sql, parameters);
        return await ReadAllAsync(cmd, map, ct);
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(string sql, Func<SpannerDataReader, T> map,
        SpannerParameterCollection? parameters = null, SpannerTransaction? transaction = null, CancellationToken ct = default)
    {
        var results = await QueryAsync(sql, map, parameters, transaction, ct);
        return results.FirstOrDefault();
    }

    public Task<int> ExecuteDmlAsync(string dml, SpannerParameterCollection? parameters = null,
        SpannerTransaction? transaction = null, CancellationToken ct = default) =>
        ExecuteCommandAsync(conn => conn.CreateDmlCommand(dml, parameters), transaction, ct);

    public Task InsertAsync(string tableName, SpannerParameterCollection columns,
        SpannerTransaction? transaction = null, CancellationToken ct = default) =>
        ExecuteCommandAsync(conn => conn.CreateInsertCommand(tableName, columns), transaction, ct);

    public Task UpdateAsync(string tableName, SpannerParameterCollection columns,
        SpannerTransaction? transaction = null, CancellationToken ct = default) =>
        ExecuteCommandAsync(conn => conn.CreateUpdateCommand(tableName, columns), transaction, ct);

    public async Task ExecuteInTransactionAsync(Func<SpannerTransaction, Task> work, CancellationToken ct = default)
    {
        await using var conn = new SpannerConnection(_connectionStringBuilder);
        await conn.OpenAsync(ct);
        await conn.RunWithRetriableTransactionAsync(async tx => await work(tx));
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<SpannerTransaction, Task<TResult>> work, CancellationToken ct = default)
    {
        await using var conn = new SpannerConnection(_connectionStringBuilder);
        await conn.OpenAsync(ct);
        return await conn.RunWithRetriableTransactionAsync(work);
    }

    private async Task<int> ExecuteCommandAsync(Func<SpannerConnection, SpannerCommand> commandFactory,
        SpannerTransaction? transaction, CancellationToken ct)
    {
        if (transaction is not null)
        {
            var txConn = (SpannerConnection)transaction.Connection!;
            using var txCmd = commandFactory(txConn);
            txCmd.Transaction = transaction;
            return await txCmd.ExecuteNonQueryAsync(ct);
        }

        await using var conn = new SpannerConnection(_connectionStringBuilder);
        await conn.OpenAsync(ct);
        return await conn.RunWithRetriableTransactionAsync(async tx =>
        {
            using var cmd = commandFactory(conn);
            cmd.Transaction = tx;
            return await cmd.ExecuteNonQueryAsync(ct);
        });
    }

    private static async Task<List<T>> ReadAllAsync<T>(SpannerCommand cmd, Func<SpannerDataReader, T> map, CancellationToken ct)
    {
        var items = new List<T>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            items.Add(map(reader));
        }
        return items;
    }
}
