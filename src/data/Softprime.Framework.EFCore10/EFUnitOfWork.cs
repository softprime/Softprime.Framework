using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Softprime.Framework.DAL;
using Softprime.Framework.DAL.Entity;
using Softprime.Framework.DAL.Repository;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Agrupa repositórios e alterações em um contexto do Entity Framework Core.
    /// </summary>
    public sealed class EFUnitOfWork<TContext> : IUnitOfWork where TContext : DbContext
    {
        private readonly Dictionary<Type, object> _repositories = new Dictionary<Type, object>();
        private IDbContextTransaction? _currentTransaction;
        private bool _disposed;

        /// <summary>
        /// Cria uma unidade de trabalho que gerencia o ciclo de vida do contexto fornecido.
        /// </summary>
        public EFUnitOfWork(TContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Context = context;
        }

        /// <summary>
        /// Contexto compartilhado pelos repositórios da unidade de trabalho.
        /// </summary>
        public TContext Context { get; }

        public void SaveChanges() => Context.SaveChanges();

        /// <summary>
        /// Persiste as alterações pendentes e retorna o número de entradas gravadas.
        /// </summary>
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Context.SaveChangesAsync(cancellationToken);

        /// <summary>
        /// Inicia uma nova transação de banco de dados na unidade de trabalho.
        /// </summary>
        public async Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_currentTransaction is not null)
            {
                throw new InvalidOperationException("Já existe uma transação ativa nesta unidade de trabalho.");
            }

            _currentTransaction = await Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            return _currentTransaction;
        }

        /// <summary>
        /// Confirma a transação ativa no banco de dados e libera seus recursos.
        /// </summary>
        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var transaction = _currentTransaction ?? Context.Database.CurrentTransaction;
            if (transaction is null)
            {
                throw new InvalidOperationException("Não há transação ativa para confirmar.");
            }

            try
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (ReferenceEquals(transaction, _currentTransaction))
                {
                    _currentTransaction = null;
                }

                await transaction.DisposeAsync().ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Reverte a transação ativa no banco de dados e libera seus recursos.
        /// </summary>
        public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var transaction = _currentTransaction ?? Context.Database.CurrentTransaction;
            if (transaction is null)
            {
                throw new InvalidOperationException("Não há transação ativa para reverter.");
            }

            try
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (ReferenceEquals(transaction, _currentTransaction))
                {
                    _currentTransaction = null;
                }

                await transaction.DisposeAsync().ConfigureAwait(false);
            }
        }

        public IRepository<TEntity> Repository<TEntity>() where TEntity : class, IEntity
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!_repositories.TryGetValue(typeof(TEntity), out var repository))
            {
                repository = new EFRepository<TEntity>(Context);
                _repositories.Add(typeof(TEntity), repository);
            }

            return (IRepository<TEntity>)repository;
        }

        /// <summary>
        /// Libera o contexto e os repositórios da unidade de trabalho.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _currentTransaction?.Dispose();
            _currentTransaction = null;
            _repositories.Clear();
            Context.Dispose();
        }
    }
}
