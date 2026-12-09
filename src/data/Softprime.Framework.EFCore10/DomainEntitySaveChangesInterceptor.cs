using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Softprime.Framework.Domain.DAL;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Interceptor opcional que executa os hooks <c>BeforeSave</c> e <c>AfterSave</c> em entidades de domínio
    /// que herdam de <see cref="Entity"/> ou <see cref="EntityWithTypedId{TId}"/>.
    /// </summary>
    public sealed class DomainEntitySaveChangesInterceptor : SaveChangesInterceptor
    {
        private static readonly ConcurrentDictionary<Type, LifecycleDelegates?> LifecycleCache = new();

        private readonly ConditionalWeakTable<DbContext, Stack<List<PendingLifecycleEntry>>> _pendingSaves = new();

        /// <summary>
        /// Dispara <c>BeforeSave</c> nas entidades adicionadas ou modificadas antes da persistência síncrona.
        /// </summary>
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            ProcessBeforeSave(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        /// <summary>
        /// Dispara <c>BeforeSave</c> nas entidades adicionadas ou modificadas antes da persistência assíncrona.
        /// </summary>
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ProcessBeforeSave(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        /// <summary>
        /// Dispara <c>AfterSave</c> nas entidades persistidas após a conclusão síncrona.
        /// </summary>
        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            ProcessAfterSave(eventData.Context);
            return base.SavedChanges(eventData, result);
        }

        /// <summary>
        /// Dispara <c>AfterSave</c> nas entidades persistidas após a conclusão assíncrona.
        /// </summary>
        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            ProcessAfterSave(eventData.Context);
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        /// <summary>
        /// Descarta o estado pendente de ciclo de vida quando a persistência síncrona falha.
        /// </summary>
        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            PopPendingEntries(eventData.Context);
            base.SaveChangesFailed(eventData);
        }

        /// <summary>
        /// Descarta o estado pendente de ciclo de vida quando a persistência assíncrona falha.
        /// </summary>
        public override Task SaveChangesFailedAsync(
            DbContextErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            PopPendingEntries(eventData.Context);
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        /// <summary>
        /// Descarta o estado pendente de ciclo de vida quando a persistência síncrona é cancelada.
        /// </summary>
        public override void SaveChangesCanceled(DbContextEventData eventData)
        {
            PopPendingEntries(eventData.Context);
            base.SaveChangesCanceled(eventData);
        }

        /// <summary>
        /// Descarta o estado pendente de ciclo de vida quando a persistência assíncrona é cancelada.
        /// </summary>
        public override Task SaveChangesCanceledAsync(
            DbContextEventData eventData,
            CancellationToken cancellationToken = default)
        {
            PopPendingEntries(eventData.Context);
            return base.SaveChangesCanceledAsync(eventData, cancellationToken);
        }

        private void ProcessBeforeSave(DbContext? context)
        {
            if (context is null)
            {
                return;
            }

            var pendingEntries = new List<PendingLifecycleEntry>();
            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                {
                    continue;
                }

                var delegates = GetLifecycleDelegates(entry.Entity.GetType());
                if (delegates is null)
                {
                    continue;
                }

                pendingEntries.Add(new PendingLifecycleEntry(entry.Entity, delegates));
            }

            var stack = _pendingSaves.GetOrCreateValue(context);
            lock (stack)
            {
                stack.Push(pendingEntries);
            }

            try
            {
                foreach (var pending in pendingEntries)
                {
                    pending.Delegates.BeforeSave(pending.Entity);
                }
            }
            catch
            {
                PopPendingEntries(context);
                throw;
            }
        }

        private void ProcessAfterSave(DbContext? context)
        {
            var pendingEntries = PopPendingEntries(context);
            if (pendingEntries is null)
            {
                return;
            }

            foreach (var pending in pendingEntries)
            {
                pending.Delegates.AfterSave(pending.Entity);
            }
        }

        private List<PendingLifecycleEntry>? PopPendingEntries(DbContext? context)
        {
            if (context is null || !_pendingSaves.TryGetValue(context, out var stack))
            {
                return null;
            }

            lock (stack)
            {
                return stack.Count > 0 ? stack.Pop() : null;
            }
        }

        private static LifecycleDelegates? GetLifecycleDelegates(Type entityType) =>
            LifecycleCache.GetOrAdd(entityType, CreateLifecycleDelegates);

        private static LifecycleDelegates? CreateLifecycleDelegates(Type entityType)
        {
            var typedEntityBase = FindEntityWithTypedIdBase(entityType);
            if (typedEntityBase is null)
            {
                return null;
            }

            var beforeSaveMethod = typedEntityBase.GetMethod(
                nameof(Entity.BeforeSave),
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                Type.EmptyTypes,
                modifiers: null);

            var afterSaveMethod = typedEntityBase.GetMethod(
                nameof(Entity.AfterSave),
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                Type.EmptyTypes,
                modifiers: null);

            if (beforeSaveMethod is null || afterSaveMethod is null)
            {
                return null;
            }

            return new LifecycleDelegates(
                CompileVoidCall(typedEntityBase, beforeSaveMethod),
                CompileVoidCall(typedEntityBase, afterSaveMethod));
        }

        private static Type? FindEntityWithTypedIdBase(Type? type)
        {
            while (type is not null && type != typeof(object))
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EntityWithTypedId<>))
                {
                    return type;
                }

                type = type.BaseType;
            }

            return null;
        }

        private static Action<object> CompileVoidCall(Type targetType, MethodInfo method)
        {
            var parameter = Expression.Parameter(typeof(object), "entity");
            var cast = Expression.Convert(parameter, targetType);
            var call = Expression.Call(cast, method);
            return Expression.Lambda<Action<object>>(call, parameter).Compile();
        }

        private sealed record LifecycleDelegates(Action<object> BeforeSave, Action<object> AfterSave);

        private readonly record struct PendingLifecycleEntry(object Entity, LifecycleDelegates Delegates);
    }
}
