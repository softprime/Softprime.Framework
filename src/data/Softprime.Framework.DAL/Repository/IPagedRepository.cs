using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Softprime.Framework.DAL.Entity;

namespace Softprime.Framework.DAL.Repository
{
    /// <summary>
    /// Contrato aditivo de paginação com contagem global (<see cref="PagedQueryResult{T}.TotalCount"/>) sem alterar <see cref="IRepository{T}.Find(Expression{Func{T, bool}}, out int, int, int)"/>.
    /// </summary>
    public interface IPagedRepository<T> where T : class, IEntity
    {
        PagedQueryResult<T> FindPaged(
            Expression<Func<T, bool>> filter = null,
            int index = 0,
            int size = 50);

        Task<PagedQueryResult<T>> FindPagedAsync(
            Expression<Func<T, bool>> filter = null,
            int index = 0,
            int size = 50,
            CancellationToken cancellationToken = default(CancellationToken));
    }
}
