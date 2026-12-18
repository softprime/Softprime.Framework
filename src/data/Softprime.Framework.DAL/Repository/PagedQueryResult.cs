using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Softprime.Framework.DAL.Repository
{
    public sealed class PagedQueryResult<T>
    {
        public PagedQueryResult(IReadOnlyList<T> items, int pageIndex, int pageSize, int totalCount)
        {
            if (items == null)
                throw new ArgumentNullException(nameof(items));
            if (pageIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(pageIndex));
            if (pageSize <= 0)
                throw new ArgumentOutOfRangeException(nameof(pageSize));
            if (totalCount < 0)
                throw new ArgumentOutOfRangeException(nameof(totalCount));

            Items = items is ReadOnlyCollection<T> readOnly
                ? readOnly
                : items.Count == 0
                    ? Array.AsReadOnly(new T[0])
                    : Array.AsReadOnly(items.ToArray());
            PageIndex = pageIndex;
            PageSize = pageSize;
            TotalCount = totalCount;
            TotalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        }

        public IReadOnlyList<T> Items { get; }

        public int PageIndex { get; }

        public int PageSize { get; }

        public int TotalCount { get; }

        public int TotalPages { get; }

        public bool HasPreviousPage => PageIndex > 0;

        public bool HasNextPage => PageIndex + 1 < TotalPages;
    }
}
