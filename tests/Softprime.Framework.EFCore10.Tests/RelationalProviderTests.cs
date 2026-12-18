using System;
using System.Data.Common;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Oracle.ManagedDataAccess.Client;
using Softprime.Framework.Domain.DAL;
using Softprime.Framework.EFCore;
using Xunit;
using Xunit.Abstractions;

namespace Softprime.Framework.EFCore10.Tests
{
    public enum RelationalProvider
    {
        SqlServer,
        Oracle
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RelationalFactAttribute : FactAttribute
    {
        public RelationalFactAttribute(RelationalProvider provider)
        {
            Skip = RelationalTestDatabase.GetUnavailableReason(provider);
        }
    }

    public sealed class RelationalProviderTests
    {
        private readonly ITestOutputHelper _output;

        public RelationalProviderTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [RelationalFact(RelationalProvider.SqlServer)]
        public Task SqlServer_CrudNullSemanticsPaginationBulkAndTransactions_ExecuteEndToEnd() =>
            RunEndToEndAsync(RelationalProvider.SqlServer);

        [RelationalFact(RelationalProvider.Oracle)]
        public Task Oracle_CrudNullSemanticsPaginationBulkAndTransactions_ExecuteEndToEnd() =>
            RunEndToEndAsync(RelationalProvider.Oracle);

        private async Task RunEndToEndAsync(RelationalProvider provider)
        {
            await using var database = await RelationalTestDatabase.OpenAsync(provider, _output);

            var services = new ServiceCollection();
            services.AddSoftprimeEFCore<RelationalContext>(
                options =>
                {
                    if (provider == RelationalProvider.SqlServer)
                    {
                        options.UseSqlServer(database.ConnectionString);
                    }
                    else
                    {
                        options.UseOracle(database.ConnectionString);
                    }
                },
                enableDomainLifecycleHooks: true);
            services.AddSingleton(database);

            await using var serviceProvider = services.BuildServiceProvider();

            using (var setupScope = serviceProvider.CreateScope())
            {
                var context = setupScope.ServiceProvider.GetRequiredService<RelationalContext>();
                if (provider == RelationalProvider.SqlServer)
                {
                    await context.Database.EnsureCreatedAsync();
                }
                else
                {
                    await database.CreateOracleTableAsync(context);
                }
            }

            using (var writeScope = serviceProvider.CreateScope())
            {
                var uow = writeScope.ServiceProvider.GetRequiredService<EFUnitOfWork<RelationalContext>>();
                var repo = (EFRepository<RelationalEntity>)uow.Repository<RelationalEntity>();

                var e1 = new RelationalEntity { Name = "Alpha", OptionalTag = "tag-a", Counter = 10 };
                e1.SetId(1);
                var e2 = new RelationalEntity { Name = "Beta", OptionalTag = null, Counter = 20 };
                e2.SetId(2);
                var e3 = new RelationalEntity { Name = "Gamma", OptionalTag = "tag-a", Counter = 30 };
                e3.SetId(3);
                await repo.SaveAsync(e1);
                await repo.SaveAsync(e2);
                await repo.SaveAsync(e3);
                await uow.SaveChangesAsync();

                e2.LifecycleMarker.Should().Be("Before+After");
            }

            using (var readScope = serviceProvider.CreateScope())
            {
                var uow = readScope.ServiceProvider.GetRequiredService<EFUnitOfWork<RelationalContext>>();
                var repo = (EFRepository<RelationalEntity>)uow.Repository<RelationalEntity>();

                string? targetNull = null;
                string? targetTag = "tag-a";
                var nullMatches = await repo.FindAsync(x => x.OptionalTag == targetNull, noTrackingWithIdentityResolution: true);
                var tagMatches = await repo.FindAsync(x => x.OptionalTag == targetTag, noTrackingWithIdentityResolution: true);

                nullMatches.Should().ContainSingle().Which.Id.Should().Be(2);
                nullMatches[0].LifecycleMarker.Should().Be("Before");
                tagMatches.Select(x => x.Id).Should().BeEquivalentTo(new[] { 1L, 3L });

                var paged = await repo.FindPagedAsync(x => x.OptionalTag == "tag-a", index: 0, size: 1);
                paged.TotalCount.Should().Be(2);
                paged.TotalPages.Should().Be(2);
                paged.Items.Should().ContainSingle();
                paged.HasNextPage.Should().BeTrue();
            }

            using (var txScope = serviceProvider.CreateScope())
            {
                var uow = txScope.ServiceProvider.GetRequiredService<EFUnitOfWork<RelationalContext>>();
                var repo = (EFRepository<RelationalEntity>)uow.Repository<RelationalEntity>();

                await using (await uow.BeginTransactionAsync())
                {
                    await repo.UpdateRangeAsync(x => x.Id == 1, x => x.Counter, 999);
                    await uow.RollbackTransactionAsync();
                }

                await using (await uow.BeginTransactionAsync())
                {
                    var updated = await repo.UpdateRangeAsync(x => x.OptionalTag == "tag-a", x => x.Counter, 50);
                    var deleted = await repo.DeleteRangeAsync(x => x.Id == 2);
                    await uow.CommitTransactionAsync();

                    updated.Should().Be(2);
                    deleted.Should().Be(1);
                }

                uow.Context.ChangeTracker.Clear();
                var remaining = await repo.AllNoTrackingWithIdentityResolution().OrderBy(x => x.Id).ToListAsync();
                remaining.Select(x => x.Id).Should().Equal(1L, 3L);
                remaining.Should().OnlyContain(x => x.Counter == 50);
            }
        }

        private sealed class RelationalContext : DbContext
        {
            private readonly RelationalTestDatabase _database;

            public RelationalContext(DbContextOptions<RelationalContext> options, RelationalTestDatabase database)
                : base(options)
            {
                _database = database;
            }

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                var entity = modelBuilder.Entity<RelationalEntity>();
                if (_database.Schema != null)
                {
                    entity.ToTable(_database.TableName, _database.Schema);
                }
                else
                {
                    entity.ToTable(_database.TableName);
                }

                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).HasColumnName("ID").ValueGeneratedNever();
                entity.Property(x => x.Name).HasColumnName("NAME").HasMaxLength(100).IsRequired();
                entity.Property(x => x.OptionalTag).HasColumnName("OPTIONAL_TAG").HasMaxLength(64);
                entity.Property(x => x.Counter).HasColumnName("COUNTER_VAL");
                entity.Property(x => x.LifecycleMarker).HasColumnName("LIFECYCLE_MARKER").HasMaxLength(64);
            }
        }

        private sealed class RelationalEntity : Entity
        {
            public string Name { get; set; } = string.Empty;
            public string? OptionalTag { get; set; }
            public int Counter { get; set; }
            public string LifecycleMarker { get; set; } = string.Empty;

            public override void BeforeSave()
            {
                LifecycleMarker = "Before";
            }

            public override void AfterSave()
            {
                LifecycleMarker += "+After";
            }
        }
    }

    internal sealed class RelationalTestDatabase : IAsyncDisposable
    {
        private const string OracleConnectionVariable = "SOFTPRIME_TEST_ORACLE_CONNECTION";
        private const string OracleSchemaVariable = "SOFTPRIME_TEST_ORACLE_SCHEMA";
        private const string OracleRequireVariable = "SOFTPRIME_TEST_REQUIRE_ORACLE";
        private const string SqlServerConnectionVariable = "SOFTPRIME_TEST_SQLSERVER_CONNECTION";
        private const string SqlServerRequireVariable = "SOFTPRIME_TEST_REQUIRE_SQLSERVER";
        private const string LocalDbInstanceVariable = "SOFTPRIME_TEST_LOCALDB_INSTANCE";
        private const string LocalDbRegistryKey = @"SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions";

        private readonly RelationalProvider _provider;
        private readonly string? _masterSqlConnectionString;
        private readonly string? _databaseName;

        private RelationalTestDatabase(
            RelationalProvider provider,
            string connectionString,
            string? schema,
            string tableName,
            string? masterSqlConnectionString,
            string? databaseName)
        {
            _provider = provider;
            ConnectionString = connectionString;
            Schema = schema;
            TableName = tableName;
            _masterSqlConnectionString = masterSqlConnectionString;
            _databaseName = databaseName;
        }

        public string ConnectionString { get; }
        public string? Schema { get; }
        public string TableName { get; }

        public static string? GetUnavailableReason(RelationalProvider provider)
        {
            if (provider == RelationalProvider.Oracle)
            {
                if (IsFlagEnabled(OracleRequireVariable))
                {
                    return null;
                }

                return string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(OracleConnectionVariable))
                    && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(OracleSchemaVariable))
                    ? $"Oracle requires {OracleConnectionVariable} and {OracleSchemaVariable} for a dedicated test schema."
                    : null;
            }

            if (IsFlagEnabled(SqlServerRequireVariable)
                || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SqlServerConnectionVariable))
                || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(LocalDbInstanceVariable)))
            {
                return null;
            }

            if (OperatingSystem.IsWindows())
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                    using var versions = machine.OpenSubKey(LocalDbRegistryKey);
                    if (versions != null && versions.SubKeyCount != 0)
                    {
                        return null;
                    }
                }
            }

            return $"SQL Server LocalDB is not installed (or set {SqlServerConnectionVariable}).";
        }

        public static async Task<RelationalTestDatabase> OpenAsync(RelationalProvider provider, ITestOutputHelper output)
        {
            if (provider == RelationalProvider.SqlServer)
            {
                var sqlConnectionString = Environment.GetEnvironmentVariable(SqlServerConnectionVariable);
                SqlConnectionStringBuilder builder;
                if (!string.IsNullOrWhiteSpace(sqlConnectionString))
                {
                    builder = new SqlConnectionStringBuilder(sqlConnectionString)
                    {
                        InitialCatalog = "master",
                        Pooling = false
                    };
                    if (builder.ConnectTimeout < 30)
                    {
                        builder.ConnectTimeout = 30;
                    }
                }
                else
                {
                    var instance = Environment.GetEnvironmentVariable(LocalDbInstanceVariable) ?? "MSSQLLocalDB";
                    if (!Regex.IsMatch(instance, @"\A[A-Za-z0-9_-]+\z"))
                    {
                        throw new InvalidOperationException("Use a LocalDB instance name without a server or connection string.");
                    }

                    builder = new SqlConnectionStringBuilder
                    {
                        DataSource = @"(localdb)\" + instance,
                        InitialCatalog = "master",
                        IntegratedSecurity = true,
                        Pooling = false,
                        ConnectTimeout = 30
                    };
                }

                var databaseName = "SoftprimeEFC10_" + Guid.NewGuid().ToString("N");
                var masterConnectionString = builder.ConnectionString;
                builder.InitialCatalog = databaseName;

                await using (var master = new SqlConnection(masterConnectionString))
                {
                    await master.OpenAsync();
                    await using var cmd = master.CreateCommand();
                    cmd.CommandText = $"CREATE DATABASE [{databaseName}]";
                    await cmd.ExecuteNonQueryAsync();
                    output.WriteLine($"EFCore10 SQL Server {master.ServerVersion} ({Environment.Version})");
                }

                return new RelationalTestDatabase(
                    provider,
                    builder.ConnectionString,
                    "dbo",
                    "SoftprimeEfCore10Items",
                    masterConnectionString,
                    databaseName);
            }

            var oracleConnectionString = Environment.GetEnvironmentVariable(OracleConnectionVariable);
            if (string.IsNullOrWhiteSpace(oracleConnectionString))
            {
                throw new InvalidOperationException($"Set {OracleConnectionVariable} to a dedicated Oracle test schema connection.");
            }

            var schema = Environment.GetEnvironmentVariable(OracleSchemaVariable)?.ToUpperInvariant();
            var oraBuilder = new OracleConnectionStringBuilder(oracleConnectionString) { Pooling = false };
            if (string.IsNullOrEmpty(schema) || !Regex.IsMatch(schema, @"\A[A-Z][A-Z0-9_]{0,29}\z")
                || !string.Equals(oraBuilder.UserID, schema, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Connect as the dedicated Oracle test schema named in {OracleSchemaVariable}.");
            }

            await using (var conn = new OracleConnection(oraBuilder.ConnectionString))
            {
                await conn.OpenAsync();
                output.WriteLine($"EFCore10 Oracle {conn.ServerVersion} ({Environment.Version})");
            }

            var tableName = "EFC10_" + Guid.NewGuid().ToString("N")[..22].ToUpperInvariant();
            return new RelationalTestDatabase(provider, oraBuilder.ConnectionString, schema, tableName, null, null);
        }

        public async Task CreateOracleTableAsync(DbContext context)
        {
            var sql = $@"CREATE TABLE ""{Schema}"".""{TableName}"" (
                ""ID"" NUMBER(19,0) NOT NULL PRIMARY KEY,
                ""NAME"" NVARCHAR2(100) NOT NULL,
                ""OPTIONAL_TAG"" NVARCHAR2(64) NULL,
                ""COUNTER_VAL"" NUMBER(10,0) NOT NULL,
                ""LIFECYCLE_MARKER"" NVARCHAR2(64) NOT NULL
            )";
            await context.Database.ExecuteSqlRawAsync(sql);
        }

        public async ValueTask DisposeAsync()
        {
            if (_provider == RelationalProvider.SqlServer && _masterSqlConnectionString != null && _databaseName != null)
            {
                SqlConnection.ClearAllPools();
                await using var master = new SqlConnection(_masterSqlConnectionString);
                await master.OpenAsync();
                await using var cmd = master.CreateCommand();
                cmd.CommandText = $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]";
                await cmd.ExecuteNonQueryAsync();
            }
            else if (_provider == RelationalProvider.Oracle && Schema != null)
            {
                await using var conn = new OracleConnection(ConnectionString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"DROP TABLE \"{Schema}\".\"{TableName}\" PURGE";
                await cmd.ExecuteNonQueryAsync();
            }
        }

        private static bool IsFlagEnabled(string variableName)
        {
            var value = Environment.GetEnvironmentVariable(variableName);
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "1", StringComparison.Ordinal);
        }
    }
}
