using System;
using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Softprime.Framework.Api
{
    /// <summary>
    /// Filtro de autorização por chave de API enviada via cabeçalho HTTP.
    /// </summary>
    public class ApiKeyAuthorizeFilter : ActionFilterAttribute
    {
        private readonly string _nameApiKey;
        private readonly byte[] _expectedApiKeyHash;

        /// <summary>
        /// Inicializa uma nova instância de <see cref="ApiKeyAuthorizeFilter"/>.
        /// </summary>
        /// <param name="nameApiKey">Nome do cabeçalho HTTP que contém a chave de API.</param>
        /// <param name="apiKey">Valor esperado da chave de API.</param>
        public ApiKeyAuthorizeFilter(string nameApiKey, string apiKey)
        {
            ArgumentNullException.ThrowIfNull(nameApiKey);
            ArgumentNullException.ThrowIfNull(apiKey);

            _nameApiKey = nameApiKey;
            _expectedApiKeyHash = SHA256.HashData(Encoding.UTF8.GetBytes(apiKey));
        }

        /// <inheritdoc />
        public override void OnActionExecuting(ActionExecutingContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (!IsAuthorized(context.HttpContext.Request.Headers))
            {
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
            }
        }

        private bool IsAuthorized(IHeaderDictionary headers)
        {
            if (!headers.TryGetValue(_nameApiKey, out var values) || values.Count != 1)
            {
                return false;
            }

            var providedApiKey = values[0];
            if (providedApiKey is null)
            {
                return false;
            }

            Span<byte> providedHash = stackalloc byte[SHA256.HashSizeInBytes];
            var maxByteCount = Encoding.UTF8.GetMaxByteCount(providedApiKey.Length);
            byte[]? rented = null;
            Span<byte> utf8Bytes = maxByteCount <= 256
                ? stackalloc byte[maxByteCount]
                : (rented = ArrayPool<byte>.Shared.Rent(maxByteCount));

            try
            {
                var written = Encoding.UTF8.GetBytes(providedApiKey, utf8Bytes);
                SHA256.HashData(utf8Bytes.Slice(0, written), providedHash);
                return CryptographicOperations.FixedTimeEquals(providedHash, _expectedApiKeyHash);
            }
            finally
            {
                if (rented != null)
                {
                    CryptographicOperations.ZeroMemory(rented.AsSpan(0, maxByteCount));
                    ArrayPool<byte>.Shared.Return(rented);
                }
            }
        }
    }
}
