using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NHibernate;
using NHibernate.Linq;
using NHibernate.Type;
using Softprime.Framework.DAL.Repository;
using Xunit;

namespace Softprime.Framework.NH.Tests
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
                new TestItem(5, "beta")
            };

            using (var repository = new NHRepository<TestItem>(CreateSession(data)))
            {
                IPagedRepository<TestItem> pagedRepo = repository;

                var page0 = pagedRepo.FindPaged(x => x.Label == "alpha", index: 0, size: 2);
                var page1 = pagedRepo.FindPaged(x => x.Label == "alpha", index: 1, size: 2);

                page0.Items.Select(x => x.Id).Should().Equal(1, 2);
                page0.TotalCount.Should().Be(4);
                page0.TotalPages.Should().Be(2);
                page0.HasPreviousPage.Should().BeFalse();
                page0.HasNextPage.Should().BeTrue();

                page1.Items.Select(x => x.Id).Should().Equal(3, 4);
                page1.TotalCount.Should().Be(4);
                page1.HasPreviousPage.Should().BeTrue();
                page1.HasNextPage.Should().BeFalse();

                var legacy = repository.Find(x => x.Label == "alpha", out var legacyTotal, index: 0, size: 2).ToList();
                legacy.Should().HaveCount(2);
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

            using (var repository = new NHRepository<TestItem>(CreateSession(data)))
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

        private static ISession CreateSession(IEnumerable<TestItem> data)
        {
            return (ISession)new QuerySessionProxy(data).GetTransparentProxy();
        }

        private sealed class QuerySessionProxy : RealProxy
        {
            private readonly IEnumerable<TestItem> _data;

            public QuerySessionProxy(IEnumerable<TestItem> data) : base(typeof(ISession))
            {
                _data = data;
            }

            public override IMessage Invoke(IMessage msg)
            {
                var call = (IMethodCallMessage)msg;
                if (call.MethodName == "Query" && call.MethodBase.IsGenericMethod)
                {
                    return new ReturnMessage(new AsyncTestQueryable<TestItem>(_data), null, 0, call.LogicalCallContext, call);
                }

                if (call.MethodName == "Dispose")
                {
                    return new ReturnMessage(null, null, 0, call.LogicalCallContext, call);
                }

                throw new NotSupportedException($"Unexpected ISession call: {call.MethodName}");
            }
        }

        private sealed class AsyncTestQueryProvider<T> : INhQueryProvider
        {
            private readonly IQueryProvider _inner;

            public AsyncTestQueryProvider(IQueryProvider inner) => _inner = inner;

            public IQueryable CreateQuery(Expression expression) => new AsyncTestQueryable<T>(expression);

            public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new AsyncTestQueryable<TElement>(expression);

            public object Execute(Expression expression) => _inner.Execute(expression);

            public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

            public Task<TResult> ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken) =>
                Task.FromResult(_inner.Execute<TResult>(expression));

            public Task<object> ExecuteAsync(Expression expression, CancellationToken cancellationToken) =>
                Task.FromResult(_inner.Execute(expression));

            public IFutureEnumerable<TResult> ExecuteFuture<TResult>(Expression expression) =>
                throw new NotSupportedException();

            public IFutureValue<TResult> ExecuteFutureValue<TResult>(Expression expression) =>
                throw new NotSupportedException();

            public void SetResultTransformerAndAdditionalCriteria(IQuery query, NhLinqExpression nhExpression, IDictionary<string, Tuple<object, IType>> parameters)
            {
            }

            public int ExecuteDml<TDml>(QueryMode queryMode, Expression expression) =>
                throw new NotSupportedException();

            public Task<int> ExecuteDmlAsync<TDml>(QueryMode queryMode, Expression expression, CancellationToken cancellationToken) =>
                throw new NotSupportedException();
        }

        private sealed class AsyncTestQueryable<T> : EnumerableQuery<T>, IQueryable<T>
        {
            public AsyncTestQueryable(IEnumerable<T> enumerable) : base(enumerable) { }
            public AsyncTestQueryable(Expression expression) : base(expression) { }

            IQueryProvider IQueryable.Provider => new AsyncTestQueryProvider<T>(this);
        }
    }
}
