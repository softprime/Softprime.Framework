using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using Softprime.Framework.DAL.Repository;
using Xunit;

namespace Softprime.Framework.EF6.Tests
{
    public sealed class PagedRepositoryTests
    {
        [Fact]
        public void FindPaged_ComputesGlobalTotalCountBeforePagingAndPreservesLegacyFind()
        {
            var data = new List<TestItem>
            {
                new TestItem(1, "alpha"),
                new TestItem(2, "alpha"),
                new TestItem(3, "alpha"),
                new TestItem(4, "alpha"),
                new TestItem(5, "alpha"),
                new TestItem(6, "beta")
            };

            using (var context = ContextFor(CreateQueryableSet(data)))
            using (var repository = new EFRepository<TestItem>(context))
            {
                IPagedRepository<TestItem> pagedRepo = repository;

                var page0 = pagedRepo.FindPaged(x => x.Label == "alpha", index: 0, size: 2);
                var page1 = pagedRepo.FindPaged(x => x.Label == "alpha", index: 1, size: 2);
                var page2 = pagedRepo.FindPaged(x => x.Label == "alpha", index: 2, size: 2);
                var outOfRange = pagedRepo.FindPaged(x => x.Label == "alpha", index: 5, size: 2);

                page0.Items.Select(x => x.Id).Should().Equal(1, 2);
                page0.TotalCount.Should().Be(5);
                page0.TotalPages.Should().Be(3);
                page0.HasPreviousPage.Should().BeFalse();
                page0.HasNextPage.Should().BeTrue();

                page1.Items.Select(x => x.Id).Should().Equal(3, 4);
                page1.TotalCount.Should().Be(5);
                page1.HasPreviousPage.Should().BeTrue();
                page1.HasNextPage.Should().BeTrue();

                page2.Items.Select(x => x.Id).Should().Equal(5);
                page2.TotalCount.Should().Be(5);
                page2.HasNextPage.Should().BeFalse();

                outOfRange.Items.Should().BeEmpty();
                outOfRange.TotalCount.Should().Be(5);

                var legacyPage = repository.Find(x => x.Label == "alpha", out var legacyTotal, index: 0, size: 2).ToList();
                legacyPage.Should().HaveCount(2);
                legacyTotal.Should().Be(2);
            }
        }

        [Fact]
        public async Task FindPagedAsync_ComputesGlobalTotalCountAndPages()
        {
            var data = new List<TestItem>
            {
                new TestItem(1, "alpha"),
                new TestItem(2, "alpha"),
                new TestItem(3, "alpha")
            };

            using (var context = ContextFor(CreateQueryableSet(data)))
            using (var repository = new EFRepository<TestItem>(context))
            {
                var page = await ((IPagedRepository<TestItem>)repository)
                    .FindPagedAsync(x => x.Label == "alpha", index: 1, size: 2);

                page.Items.Select(x => x.Id).Should().Equal(3);
                page.TotalCount.Should().Be(3);
                page.TotalPages.Should().Be(2);
                page.HasPreviousPage.Should().BeTrue();
                page.HasNextPage.Should().BeFalse();
            }
        }

        [Fact]
        public void PagedQueryResult_ValidatesArguments()
        {
            Action nullItems = () => new PagedQueryResult<TestItem>(null, 0, 10, 0);
            Action negIndex = () => new PagedQueryResult<TestItem>(Array.Empty<TestItem>(), -1, 10, 0);
            Action zeroSize = () => new PagedQueryResult<TestItem>(Array.Empty<TestItem>(), 0, 0, 0);
            Action negTotal = () => new PagedQueryResult<TestItem>(Array.Empty<TestItem>(), 0, 10, -1);

            nullItems.Should().ThrowExactly<ArgumentNullException>();
            negIndex.Should().ThrowExactly<ArgumentOutOfRangeException>();
            zeroSize.Should().ThrowExactly<ArgumentOutOfRangeException>();
            negTotal.Should().ThrowExactly<ArgumentOutOfRangeException>();
        }

        private static DbContext ContextFor(Mock<DbSet<TestItem>> set)
        {
            var context = new Mock<DbContext>();
            context.Setup(db => db.Set<TestItem>()).Returns(set.Object);
            return context.Object;
        }

        private static Mock<DbSet<TestItem>> CreateQueryableSet(IEnumerable<TestItem> items)
        {
            var queryable = new TestAsyncEnumerable<TestItem>(items);
            var set = new Mock<DbSet<TestItem>>();
            set.As<IDbAsyncEnumerable<TestItem>>().Setup(m => m.GetAsyncEnumerator())
                .Returns(() => new TestAsyncEnumerator<TestItem>(items.GetEnumerator()));
            set.As<IQueryable<TestItem>>().Setup(m => m.Provider).Returns(new TestAsyncQueryProvider<TestItem>(queryable.AsQueryable().Provider));
            set.As<IQueryable<TestItem>>().Setup(m => m.Expression).Returns(queryable.AsQueryable().Expression);
            set.As<IQueryable<TestItem>>().Setup(m => m.ElementType).Returns(typeof(TestItem));
            set.As<IQueryable<TestItem>>().Setup(m => m.GetEnumerator()).Returns(() => items.GetEnumerator());
            return set;
        }

        private sealed class TestAsyncQueryProvider<TEntity> : IDbAsyncQueryProvider
        {
            private readonly IQueryProvider _inner;

            public TestAsyncQueryProvider(IQueryProvider inner)
            {
                _inner = inner;
            }

            public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);

            public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);

            public object Execute(Expression expression) => _inner.Execute(expression);

            public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

            public Task<object> ExecuteAsync(Expression expression, CancellationToken cancellationToken) =>
                Task.FromResult(Execute(expression));

            public Task<TResult> ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken) =>
                Task.FromResult(Execute<TResult>(expression));
        }

        private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IDbAsyncEnumerable<T>, IQueryable<T>
        {
            public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
            public TestAsyncEnumerable(Expression expression) : base(expression) { }

            public IDbAsyncEnumerator<T> GetAsyncEnumerator() =>
                new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

            IDbAsyncEnumerator IDbAsyncEnumerable.GetAsyncEnumerator() => GetAsyncEnumerator();

            IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
        }

        private sealed class TestAsyncEnumerator<T> : IDbAsyncEnumerator<T>
        {
            private readonly IEnumerator<T> _inner;

            public TestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;

            public void Dispose() => _inner.Dispose();

            public Task<bool> MoveNextAsync(CancellationToken cancellationToken) => Task.FromResult(_inner.MoveNext());

            public T Current => _inner.Current;

            object IDbAsyncEnumerator.Current => Current;
        }
    }
}
