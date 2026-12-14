using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Softprime.Framework.EFCore
{
    /// <summary>
    /// Representa uma página imutável de resultados retornada por consultas paginadas.
    /// </summary>
    /// <typeparam name="T">Tipo dos itens da página.</typeparam>
    public sealed class PagedResult<T>
    {
        /// <summary>
        /// Cria uma instância imutável de resultado paginado.
        /// </summary>
        /// <param name="items">Itens pertencentes à página atual.</param>
        /// <param name="pageIndex">Índice baseado em zero da página atual.</param>
        /// <param name="pageSize">Quantidade máxima de itens por página.</param>
        /// <param name="totalCount">Quantidade total de itens disponíveis na consulta.</param>
        public PagedResult(IReadOnlyList<T> items, int pageIndex, int pageSize, int totalCount)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
            ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

            Items = items is ReadOnlyCollection<T> readOnly
                ? readOnly
                : items.Count == 0
                    ? Array.AsReadOnly(Array.Empty<T>())
                    : Array.AsReadOnly(items.ToArray());
            PageIndex = pageIndex;
            PageSize = pageSize;
            TotalCount = totalCount;
            TotalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        }

        /// <summary>
        /// Itens da página atual.
        /// </summary>
        public IReadOnlyList<T> Items { get; }

        /// <summary>
        /// Índice baseado em zero da página atual.
        /// </summary>
        public int PageIndex { get; }

        /// <summary>
        /// Quantidade máxima de itens por página.
        /// </summary>
        public int PageSize { get; }

        /// <summary>
        /// Total de registros encontrados antes da paginação.
        /// </summary>
        public int TotalCount { get; }

        /// <summary>
        /// Total de páginas calculado a partir de <see cref="TotalCount"/> e <see cref="PageSize"/>.
        /// </summary>
        public int TotalPages { get; }

        /// <summary>
        /// Indica se existe uma página anterior à página atual.
        /// </summary>
        public bool HasPreviousPage => PageIndex > 0;

        /// <summary>
        /// Indica se existe uma próxima página após a página atual.
        /// </summary>
        public bool HasNextPage => PageIndex + 1 < TotalPages;
    }
}
