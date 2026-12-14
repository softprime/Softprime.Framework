using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Construtor fluente para definir alterações em lote compatíveis com EF Core 8 e EF Core 10.
    /// </summary>
    /// <typeparam name="TEntity">Tipo da entidade alvo da atualização em lote.</typeparam>
    public sealed class BulkUpdateBuilder<TEntity>
    {
#if NET10_0_OR_GREATER
        private readonly List<Action<UpdateSettersBuilder<TEntity>>> _setters = new();
#else
        private static readonly MethodInfo SetPropertyConstantMethod = FindSetPropertyMethod(isValueExpression: false);
        private static readonly MethodInfo SetPropertyExpressionMethod = FindSetPropertyMethod(isValueExpression: true);

        private readonly List<Func<Expression, Expression>> _setters = new();
#endif

        /// <summary>
        /// Define a atribuição de um valor constante ou variável para a propriedade selecionada.
        /// </summary>
        /// <typeparam name="TProperty">Tipo da propriedade atualizada.</typeparam>
        /// <param name="propertyExpression">Expressão que seleciona a propriedade da entidade.</param>
        /// <param name="value">Novo valor a ser atribuído.</param>
        /// <returns>O próprio construtor para encadeamento.</returns>
        public BulkUpdateBuilder<TEntity> SetProperty<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            TProperty value)
        {
            ArgumentNullException.ThrowIfNull(propertyExpression);

#if NET10_0_OR_GREATER
            _setters.Add(builder => builder.SetProperty(propertyExpression, value));
#else
            var setPropertyMethod = SetPropertyConstantMethod.MakeGenericMethod(typeof(TProperty));
            Expression<Func<TProperty>> valueAccessor = () => value;
            var valueNode = valueAccessor.Body;
            _setters.Add(calls => Expression.Call(calls, setPropertyMethod, propertyExpression, valueNode));
#endif
            return this;
        }

        /// <summary>
        /// Define a atribuição de uma expressão calculada para a propriedade selecionada.
        /// </summary>
        /// <typeparam name="TProperty">Tipo da propriedade atualizada.</typeparam>
        /// <param name="propertyExpression">Expressão que seleciona a propriedade da entidade.</param>
        /// <param name="valueExpression">Expressão traduzível para SQL que calcula o novo valor.</param>
        /// <returns>O próprio construtor para encadeamento.</returns>
        public BulkUpdateBuilder<TEntity> SetProperty<TProperty>(
            Expression<Func<TEntity, TProperty>> propertyExpression,
            Expression<Func<TEntity, TProperty>> valueExpression)
        {
            ArgumentNullException.ThrowIfNull(propertyExpression);
            ArgumentNullException.ThrowIfNull(valueExpression);

#if NET10_0_OR_GREATER
            _setters.Add(builder => builder.SetProperty(propertyExpression, valueExpression));
#else
            var setPropertyMethod = SetPropertyExpressionMethod.MakeGenericMethod(typeof(TProperty));
            _setters.Add(calls => Expression.Call(calls, setPropertyMethod, propertyExpression, valueExpression));
#endif
            return this;
        }

        internal Task<int> ExecuteAsync(IQueryable<TEntity> query, CancellationToken cancellationToken)
        {
            if (_setters.Count == 0)
            {
                throw new InvalidOperationException("Pelo menos uma propriedade deve ser informada para atualização em lote.");
            }

#if NET10_0_OR_GREATER
            return query.ExecuteUpdateAsync(builder =>
            {
                foreach (var setter in _setters)
                {
                    setter(builder);
                }
            }, cancellationToken);
#else
            var callsParameter = Expression.Parameter(typeof(SetPropertyCalls<TEntity>), "calls");
            Expression body = callsParameter;
            foreach (var setter in _setters)
            {
                body = setter(body);
            }

            var lambda = Expression.Lambda<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>>(body, callsParameter);
            return query.ExecuteUpdateAsync(lambda, cancellationToken);
#endif
        }

#if !NET10_0_OR_GREATER
        private static MethodInfo FindSetPropertyMethod(bool isValueExpression) =>
            typeof(SetPropertyCalls<TEntity>)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(method =>
                    method.Name == nameof(SetPropertyCalls<TEntity>.SetProperty) &&
                    method.GetParameters() is { Length: 2 } parameters &&
                    parameters[1].ParameterType.IsGenericParameter != isValueExpression);
#endif
    }
}
