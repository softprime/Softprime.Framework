#if NET10_0_OR_GREATER
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Softprime.Framework.Api.Client
{
    public sealed class SystemTextJsonApiClientSerializer : IApiClientSerializer
    {
        private static readonly JsonSerializerOptions DefaultOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly JsonSerializerOptions _options;

        public SystemTextJsonApiClientSerializer()
            : this(DefaultOptions)
        {
        }

        public SystemTextJsonApiClientSerializer(JsonSerializerOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public HttpContent CreateJsonContent<TModel>(TModel model)
        {
            var json = JsonSerializer.Serialize(model, _options);
            var stringContent = new StringContent(json, Encoding.UTF8);
            stringContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return stringContent;
        }

        public async Task<TResult> DeserializeAsync<TResult>(HttpContent content)
        {
            if (content == null)
            {
                return default;
            }

            var data = await content.ReadAsStringAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(data))
            {
                return default;
            }

            return JsonSerializer.Deserialize<TResult>(data, _options);
        }
    }
}
#endif
