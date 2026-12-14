using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Softprime.Framework.DAL;
using Softprime.Framework.DAL.Entity;
using Softprime.Framework.DAL.Repository;
using Softprime.Framework.Domain.DAL;
using Softprime.Framework.EFCore;
using Xunit;

namespace Softprime.Framework.EFCore10.Tests
{
    public sealed class EFCoreTests : IDisposable
    {
        private readonly SqliteConnection _connection = new SqliteConnection("Data Source=:memory:");
        private readonly EFUnitOfWork<TestContext> _unitOfWork;

        public EFCoreTests()
        {
            _connection.Open();
            var options = new DbContextOptionsBuilder<TestContext>().UseSqlite(_connection).Options;
            var context = new TestContext(options);
            context.Database.EnsureCreated();
            _unitOfWork = new EFUnitOfWork<TestContext>(context);
        }

        [Fact]
        public async Task Repository_ChangedEntities_CreatesReadsUpdatesAndDeletes()
        {
            var repository = _unitOfWork.Repository<TestEntity>();
            var entity = new TestEntity { Name = "Original" };

            await repository.SaveOrUpdateAsync(entity);
            var inserts = await _unitOfWork.SaveChangesAsync();
            _unitOfWork.Context.ChangeTracker.Clear();
            var saved = await repository.GetAsync(entity.Id);
            saved.Should().NotBeNull();
            saved!.Name = "Atualizado";
            await repository.UpdateAsync(saved);
            await _unitOfWork.SaveChangesAsync();
            _unitOfWork.Context.ChangeTracker.Clear();
            var updated = repository.Get(item => item.Id == entity.Id);
            await repository.DeleteAsync(item => item.Id == entity.Id);
            var deletes = await _unitOfWork.SaveChangesAsync();

            inserts.Should().Be(1);
            entity.Id.Should().BeGreaterThan(0);
            updated!.Name.Should().Be("Atualizado");
            deletes.Should().Be(1);
            repository.Get(entity.Id).Should().BeNull();
            _unitOfWork.Repository<TestEntity>().Should().BeSameAs(repository);
        }

        [Fact]
        public void Find_PartialPage_ReportsItemCountForThatPage()
        {
            var repository = _unitOfWork.Repository<TestEntity>();
            for (var item = 0; item < 5; item++)
                repository.Save(new TestEntity { Name = "Incluído" });
            repository.Save(new TestEntity { Name = "Excluído" });
            _unitOfWork.SaveChanges();

            var page = repository.Find(item => item.Name == "Incluído", out var total, 2, 2).ToList();
            var emptyPage = repository.Find(item => item.Name == "Incluído", out var emptyTotal, 3, 2).ToList();

            page.Should().ContainSingle().Which.Name.Should().Be("Incluído");
            total.Should().Be(1);
            emptyPage.Should().BeEmpty();
            emptyTotal.Should().Be(0);
        }

        [Fact]
        public async Task SaveChanges_CommitAndRollback_PersistsOnlyCommittedChanges()
        {
            var repository = _unitOfWork.Repository<TestEntity>();

            await using (var transaction = await _unitOfWork.Context.Database.BeginTransactionAsync())
            {
                repository.Save(new TestEntity { Name = "Confirmado" });
                _unitOfWork.SaveChanges();
                await transaction.CommitAsync();
            }

            await using (var transaction = await _unitOfWork.Context.Database.BeginTransactionAsync())
            {
                repository.Save(new TestEntity { Name = "Revertido" });
                await _unitOfWork.SaveChangesAsync();
                await transaction.RollbackAsync();
            }

            _unitOfWork.Context.ChangeTracker.Clear();
            var names = await repository.All().Select(item => item.Name).ToListAsync();
            names.Should().Equal("Confirmado");
        }

        [Fact]
        public async Task FindPagedAsync_ReturnsGlobalTotalCountAndPageMetadata()
        {
            var repository = _unitOfWork.Repository<TestEntity>();
            for (var i = 1; i <= 5; i++)
                repository.Save(new TestEntity { Name = $"Item-{i}", GroupName = "Incluído" });
            repository.Save(new TestEntity { Name = "Outro", GroupName = "Excluído" });
            await _unitOfWork.SaveChangesAsync();

            var page = await ((EFRepository<TestEntity>)repository).FindPagedAsync(
                item => item.GroupName == "Incluído", index: 1, size: 2);
            var emptyPage = await ((EFRepository<TestEntity>)repository).FindPagedAsync(
                item => item.GroupName == "Incluído", index: 3, size: 2);

            page.Items.Should().HaveCount(2);
            page.PageIndex.Should().Be(1);
            page.PageSize.Should().Be(2);
            page.TotalCount.Should().Be(5);
            page.TotalPages.Should().Be(3);
            page.HasPreviousPage.Should().BeTrue();
            page.HasNextPage.Should().BeTrue();

            emptyPage.Items.Should().BeEmpty();
            emptyPage.TotalCount.Should().Be(5);
            emptyPage.TotalPages.Should().Be(3);
            emptyPage.HasPreviousPage.Should().BeTrue();
            emptyPage.HasNextPage.Should().BeFalse();
        }

        [Fact]
        public async Task Query_NoTrackingWithIdentityResolutionAndSplitQuery_ResolvesSharedParent()
        {
            var parent = new ParentEntity { Title = "Pai" };
            _unitOfWork.Context.Add(parent);
            _unitOfWork.Context.Add(new ChildEntity { Label = "Filho 1", Parent = parent });
            _unitOfWork.Context.Add(new ChildEntity { Label = "Filho 2", Parent = parent });
            await _unitOfWork.SaveChangesAsync();
            _unitOfWork.Context.ChangeTracker.Clear();

            var childRepo = (EFRepository<ChildEntity>)_unitOfWork.Repository<ChildEntity>();
            var children = await childRepo
                .AllNoTrackingWithIdentityResolution(splitQuery: true)
                .Include(c => c.Parent)
                .ToListAsync();

            children.Should().HaveCount(2);
            children[0].Parent.Should().BeSameAs(children[1].Parent);
            _unitOfWork.Context.ChangeTracker.Entries().Should().BeEmpty();

            var parentRepo = (EFRepository<ParentEntity>)_unitOfWork.Repository<ParentEntity>();
            var parents = await parentRepo.FindAsync(p => p.Title == "Pai", noTrackingWithIdentityResolution: true, splitQuery: true);
            parents.Should().ContainSingle().Which.Title.Should().Be("Pai");
        }

        [Fact]
        public async Task BulkOperations_UpdateRangeAsyncAndDeleteRangeAsync_ExecuteDirectlyInDatabase()
        {
            var repo = (EFRepository<TestEntity>)_unitOfWork.Repository<TestEntity>();
            repo.Save(new TestEntity { Name = "A1", GroupName = "Lote" });
            repo.Save(new TestEntity { Name = "A2", GroupName = "Lote" });
            repo.Save(new TestEntity { Name = "B1", GroupName = "Manter" });
            await _unitOfWork.SaveChangesAsync();
            _unitOfWork.Context.ChangeTracker.Clear();

            var updated = await repo.UpdateRangeAsync(
                e => e.GroupName == "Lote",
                builder => builder.SetProperty(e => e.Name, e => e.Name + "-Atualizado"));
            var singleUpdated = await repo.UpdateRangeAsync(
                e => e.GroupName == "Manter",
                e => e.Name,
                "B1-Direto");
            var deleted = await repo.DeleteRangeAsync(e => e.GroupName == "Lote");

            updated.Should().Be(2);
            singleUpdated.Should().Be(1);
            deleted.Should().Be(2);

            var remaining = await repo.All().ToListAsync();
            remaining.Should().ContainSingle().Which.Name.Should().Be("B1-Direto");
        }

        [Fact]
        public async Task UnitOfWorkTransactions_CommitAndRollbackAsync_BehaveCorrectly()
        {
            var repository = _unitOfWork.Repository<TestEntity>();

            await _unitOfWork.BeginTransactionAsync();
            repository.Save(new TestEntity { Name = "CommitTx" });
            await _unitOfWork.SaveChangesAsync();
            await _unitOfWork.CommitTransactionAsync();

            await _unitOfWork.BeginTransactionAsync();
            repository.Save(new TestEntity { Name = "RollbackTx" });
            await _unitOfWork.SaveChangesAsync();
            await _unitOfWork.RollbackTransactionAsync();

            _unitOfWork.Context.ChangeTracker.Clear();
            var names = await repository.All().Select(e => e.Name).ToListAsync();
            names.Should().Equal("CommitTx");
        }

        [Fact]
        public async Task AddSoftprimeEFCore_LifecycleHooks_AreOptInViaInterceptor()
        {
            using var conn = new SqliteConnection("Data Source=:memory:");
            await conn.OpenAsync();

            // 1. Sem interceptor (padrão): hooks não são disparados
            var defaultServices = new ServiceCollection();
            defaultServices.AddSoftprimeEFCore<TestContext>(opt => opt.UseSqlite(conn));
            await using (var sp = defaultServices.BuildServiceProvider())
            await using (var scope = sp.CreateAsyncScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<TestContext>();
                await ctx.Database.EnsureCreatedAsync();

                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var repo = scope.ServiceProvider.GetRequiredService<IRepository<DomainHookEntity>>();
                var entity = new DomainHookEntity { Title = "SemHook" };
                await repo.SaveAsync(entity);
                uow.SaveChanges();

                entity.BeforeSaveCount.Should().Be(0);
                entity.AfterSaveCount.Should().Be(0);
            }

            // 2. Com interceptor habilitado (opt-in): BeforeSave e AfterSave disparam
            var hookServices = new ServiceCollection();
            hookServices.AddSoftprimeEFCore<TestContext>(opt => opt.UseSqlite(conn), enableDomainLifecycleHooks: true);
            await using (var sp = hookServices.BuildServiceProvider())
            await using (var scope = sp.CreateAsyncScope())
            {
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var repo = scope.ServiceProvider.GetRequiredService<IRepository<DomainHookEntity>>();
                var typedEntity = new DomainHookEntity { Title = "ComHook" };
                var longEntity = new LongDomainHookEntity { Title = "LongComHook" };

                await repo.SaveAsync(typedEntity);
                await uow.Repository<LongDomainHookEntity>().SaveAsync(longEntity);
                await scope.ServiceProvider.GetRequiredService<EFUnitOfWork<TestContext>>().SaveChangesAsync();

                typedEntity.BeforeSaveCount.Should().Be(1);
                typedEntity.AfterSaveCount.Should().Be(1);
                longEntity.BeforeSaveCount.Should().Be(1);
                longEntity.AfterSaveCount.Should().Be(1);
            }
        }

        public void Dispose()
        {
            _unitOfWork.Dispose();
            _connection.Dispose();
        }

        private sealed class TestContext(DbContextOptions<TestContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<TestEntity>().HasKey(entity => entity.Id);
                modelBuilder.Entity<ParentEntity>().HasKey(entity => entity.Id);
                modelBuilder.Entity<ChildEntity>().HasKey(entity => entity.Id);
                modelBuilder.Entity<DomainHookEntity>().HasKey(entity => entity.Id);
                modelBuilder.Entity<LongDomainHookEntity>().HasKey(entity => entity.Id);
            }
        }

        private sealed class TestEntity : IEntity<int>
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public string GroupName { get; set; } = string.Empty;

            public bool IsTransient() => Id == 0;

            public IEnumerable<PropertyInfo> GetSignatureProperties() => Array.Empty<PropertyInfo>();
        }

        private sealed class ParentEntity : IEntity<int>
        {
            public int Id { get; set; }
            public string Title { get; set; } = string.Empty;
            public List<ChildEntity> Children { get; set; } = new();
            public bool IsTransient() => Id == 0;
            public IEnumerable<PropertyInfo> GetSignatureProperties() => Array.Empty<PropertyInfo>();
        }

        private sealed class ChildEntity : IEntity<int>
        {
            public int Id { get; set; }
            public string Label { get; set; } = string.Empty;
            public int ParentId { get; set; }
            public ParentEntity? Parent { get; set; }
            public bool IsTransient() => Id == 0;
            public IEnumerable<PropertyInfo> GetSignatureProperties() => Array.Empty<PropertyInfo>();
        }

        private sealed class DomainHookEntity : EntityWithTypedId<Guid>
        {
            public string Title { get; set; } = string.Empty;
            public int BeforeSaveCount { get; private set; }
            public int AfterSaveCount { get; private set; }

            public override void BeforeSave() => BeforeSaveCount++;
            public override void AfterSave() => AfterSaveCount++;
        }

        private sealed class LongDomainHookEntity : Entity
        {
            public string Title { get; set; } = string.Empty;
            public int BeforeSaveCount { get; private set; }
            public int AfterSaveCount { get; private set; }

            public override void BeforeSave() => BeforeSaveCount++;
            public override void AfterSave() => AfterSaveCount++;
        }
    }
}
