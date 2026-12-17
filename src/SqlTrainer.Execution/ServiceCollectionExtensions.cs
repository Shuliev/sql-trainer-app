using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SqlTrainer.Core.Abstractions;

namespace SqlTrainer.Execution;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSqlTrainerExecution(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IDatabaseInspector, SqliteDatabaseInspector>();
        services.AddSingleton<IQueryExecutor, SqliteQueryExecutor>();
        services.AddSingleton<IResultComparer, ResultSetComparer>();
        return services;
    }
}
