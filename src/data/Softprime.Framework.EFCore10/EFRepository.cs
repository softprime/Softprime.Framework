using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Softprime.Framework.DAL.Entity;
using Softprime.Framework.DAL.Repository;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Implementa o repositório da DAL com o contexto do Entity Framework Core fornecido.
    /// </summary>
    public sealed class EFRepository<TEntity> : IRepository<TEntity> where TEntity : class, IEntity
    {
        private readonly DbContext _context;

        /// <summary>
        /// Cria um repositório que usa o contexto fornecido durante a unidade de trabalho.
        /// </summary>
        public EFRepository(DbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        private DbSet<TEntity> Entities => _context.Set<TEntity>();

        public IQueryable<TEntity> All() => Entities;

        /// <summary>
        /// Retorna uma consulta para o conjunto de entidades com suporte opcional a não rastreamento
        /// com resolução de identidade e divisão de consultas.
        /// </summary>
        public IQueryable<TEntity> Query(bool noTrackingWithIdentityResolution = false, bool splitQuery = false)
        {
            IQueryable<TEntity> query = Entities;

            if (noTrackingWithIdentityResolution)
            {
                query = query.AsNoTrackingWithIdentityResolution();
            }

            if (splitQuery)
            {
                query = query.AsSplitQuery();
            }

            return query;
        }

        /// <summary>
        /// Retorna todas as entidades sem rastreamento de alterações e com resolução de identidade.
        /// </summary>
        public IQueryable<TEntity> AllNoTrackingWithIdentityResolution(bool splitQuery = false) =>
            Query(noTrackingWithIdentityResolution: true, splitQuery: splitQuery);

        public IQueryable<TEntity> Find(Expression<Func<TEntity, bool>> predicate) =>
            Entities.Where(predicate);

        /// <summary>
        /// Executa uma consulta filtrada de forma assíncrona com suporte opcional a não rastreamento
        /// com resolução de identidade e divisão de consultas.
        /// </summary>
        public Task<List<TEntity>> FindAsync(
            Expression<Func<TEntity, bool>> predicate,
            bool noTrackingWithIdentityResolution = false,
            bool splitQuery = false,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return Query(noTrackingWithIdentityResolution, splitQuery)
                .Where(predicate)
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Filtra e pagina os resultados. O total corresponde à quantidade de itens da página.
        /// </summary>
        public IQueryable<TEntity> Find(Expression<Func<TEntity, bool>> filter, out int total, int index = 0, int size = 50)
        {
            var page = Find(filter).Skip(index * size).Take(size);
            total = page.Count();
            return page;
        }

        /// <summary>
        /// Filtra e pagina os resultados de forma assíncrona, calculando o total de registros antes de paginar.
        /// </summary>
        public async Task<PagedResult<TEntity>> FindPagedAsync(
            Expression<Func<TEntity, bool>>? filter = null,
            int index = 0,
            int size = 50,
            CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

            IQueryable<TEntity> query = filter is null ? Entities : Entities.Where(filter);
            var totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
            var items = totalCount == 0
                ? new List<TEntity>()
                : await query.Skip(index * size).Take(size).ToListAsync(cancellationToken).ConfigureAwait(false);

            return new PagedResult<TEntity>(items, index, size, totalCount);
        }

        // As buscas retornam null quando não há resultado. A assinatura legada da DAL não expressa isso.
#pragma warning disable CS8766
        public TEntity? Get(Expression<Func<TEntity, bool>> predicate) =>
            Entities.SingleOrDefault(predicate);

        public TEntity? Get(object key) => Entities.Find(key);

        public TEntity? Load(object key) => Get(key);
#pragma warning restore CS8766

        public void Delete(TEntity entity) => Entities.Remove(entity);

        public void Delete(Expression<Func<TEntity, bool>> predicate) =>
            Entities.RemoveRange(Find(predicate));

        public TEntity Save(TEntity entity) => Entities.Add(entity).Entity;

        public TEntity SaveOrUpdate(TEntity entity) =>
            entity.IsTransient() ? Save(entity) : Merge(entity);

        public void Update(TEntity entity) => Entities.Update(entity);

        public TEntity Merge(TEntity entity) => Entities.Update(entity).Entity;

#pragma warning disable CS8613
        public Task<TEntity?> GetAsync(Expression<Func<TEntity, bool>> predicate) =>
            Entities.SingleOrDefaultAsync(predicate);

        public Task<TEntity?> GetAsync(object key) => Entities.FindAsync(key).AsTask();

        public Task<TEntity?> LoadAsync(object key) => GetAsync(key);
#pragma warning restore CS8613

        public Task DeleteAsync(TEntity entity)
        {
            Delete(entity);
            return Task.CompletedTask;
        }

        public async Task DeleteAsync(Expression<Func<TEntity, bool>> predicate)
        {
            var entities = await Find(predicate).ToListAsync().ConfigureAwait(false);
            Entities.RemoveRange(entities);
        }

        /// <summary>
        /// Exclui em lote no banco de dados as entidades que atendem ao predicado sem carregá-las em memória.
        /// </summary>
        public Task<int> DeleteRangeAsync(
            Expression<Func<TEntity, bool>> predicate,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            return Entities.Where(predicate).ExecuteDeleteAsync(cancellationToken);
        }

        /// <summary>
        /// Atualiza em lote no banco de dados as entidades que atendem ao predicado sem carregá-las em memória.
        /// </summary>
        public Task<int> UpdateRangeAsync(
            Expression<Func<TEntity, bool>> predicate,
            Action<BulkUpdateBuilder<TEntity>> setProperties) =>
            UpdateRangeAsync(predicate, setProperties, CancellationToken.None);

        /// <summary>
        /// Atualiza em lote no banco de dados as entidades que atendem ao predicado sem carregá-las em memória.
        /// </summary>
        public Task<int> UpdateRangeAsync(
            Expression<Func<TEntity, bool>> predicate,
            Action<BulkUpdateBuilder<TEntity>> setProperties,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(setProperties);

            var builder = new BulkUpdateBuilder<TEntity>();
            setProperties(builder);
            return builder.ExecuteAsync(Entities.Where(predicate), cancellationToken);
        }

        /// <summary>
        /// Atualiza em lote no banco de dados uma propriedade das entidades que atendem ao predicado sem carregá-las em memória.
        /// </summary>
        public Task<int> UpdateRangeAsync<TProperty>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TProperty>> propertyExpression,
            TProperty value) =>
            UpdateRangeAsync(predicate, propertyExpression, value, CancellationToken.None);

        /// <summary>
        /// Atualiza em lote no banco de dados uma propriedade das entidades que atendem ao predicado sem carregá-las em memória.
        /// </summary>
        public Task<int> UpdateRangeAsync<TProperty>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TProperty>> propertyExpression,
            TProperty value,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(propertyExpression);

            return UpdateRangeAsync(
                predicate,
                builder => builder.SetProperty(propertyExpression, value),
                cancellationToken);
        }

        /// <summary>
        /// Atualiza em lote no banco de dados uma propriedade com base em uma expressão para as entidades que atendem ao predicado.
        /// </summary>
        public Task<int> UpdateRangeAsync<TProperty>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Expression<Func<TEntity, TProperty>> valueExpression) =>
            UpdateRangeAsync(predicate, propertyExpression, valueExpression, CancellationToken.None);

        /// <summary>
        /// Atualiza em lote no banco de dados uma propriedade com base em uma expressão para as entidades que atendem ao predicado.
        /// </summary>
        public Task<int> UpdateRangeAsync<TProperty>(
            Expression<Func<TEntity, bool>> predicate,
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Expression<Func<TEntity, TProperty>> valueExpression,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            ArgumentNullException.ThrowIfNull(propertyExpression);
            ArgumentNullException.ThrowIfNull(valueExpression);

            return UpdateRangeAsync(
                predicate,
                builder => builder.SetProperty(propertyExpression, valueExpression),
                cancellationToken);
        }

        public async Task<TEntity> SaveAsync(TEntity entity) =>
            (await Entities.AddAsync(entity).ConfigureAwait(false)).Entity;

        public Task<TEntity> SaveOrUpdateAsync(TEntity entity) =>
            entity.IsTransient() ? SaveAsync(entity) : MergeAsync(entity);

        public Task UpdateAsync(TEntity entity)
        {
            Update(entity);
            return Task.CompletedTask;
        }

        public Task<TEntity> MergeAsync(TEntity entity) =>
            Task.FromResult(Merge(entity));

        /// <summary>
        /// O ciclo de vida do contexto é gerenciado pela unidade de trabalho.
        /// </summary>
        public void Dispose()
        {
        }
    }
}
