using Google.Cloud.Spanner.Data;

namespace Shared.Data.Spanner;

public interface ISpannerDbExecutor
{
    Task<List<T>> QueryAsync<T>(string sql, Func<SpannerDataReader, T> map,
        SpannerParameterCollection? parameters = null, SpannerTransaction? transaction = null, CancellationToken ct = default);

    Task<T?> QuerySingleOrDefaultAsync<T>(string sql, Func<SpannerDataReader, T> map,
        SpannerParameterCollection? parameters = null, SpannerTransaction? transaction = null, CancellationToken ct = default);

    Task<int> ExecuteDmlAsync(string dml, SpannerParameterCollection? parameters = null,
        SpannerTransaction? transaction = null, CancellationToken ct = default);

    Task InsertAsync(string tableName, SpannerParameterCollection columns,
        SpannerTransaction? transaction = null, CancellationToken ct = default);

    Task UpdateAsync(string tableName, SpannerParameterCollection columns,
        SpannerTransaction? transaction = null, CancellationToken ct = default);

    Task ExecuteInTransactionAsync(Func<SpannerTransaction, Task> work, CancellationToken ct = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(Func<SpannerTransaction, Task<TResult>> work, CancellationToken ct = default);
}
