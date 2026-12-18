using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace Softprime.Framework.Api.Client
{
    public abstract class ApiClientBase
    {
        private readonly IApiClientSerializer _serializer;

        protected ApiClientBase(string uriService, string baseUrl)
            : this(CreateHttpClient(baseUrl), uriService, null, null, null, configureTimeout: true)
        {
        }

        protected ApiClientBase(string uriService, string baseUrl, string apiKey)
            : this(CreateHttpClient(baseUrl), uriService, apiKey, null, null, configureTimeout: true)
        {
        }

        protected ApiClientBase(string uriService, string baseUrl, string apiKey, string tenantKey)
            : this(CreateHttpClient(baseUrl), uriService, apiKey, tenantKey, null, configureTimeout: true)
        {
        }

        protected ApiClientBase(HttpClient client, string uriService, string apiKey = null, string tenantKey = null, IApiClientSerializer serializer = null)
            : this(client, uriService, apiKey, tenantKey, serializer, configureTimeout: false)
        {
        }

        private ApiClientBase(HttpClient client, string uriService, string apiKey, string tenantKey, IApiClientSerializer serializer, bool configureTimeout)
        {
            if (client == null)
            {
                throw new ArgumentNullException(nameof(client));
            }

            if (uriService == null)
            {
                throw new ArgumentNullException(nameof(uriService));
            }

            UriService = uriService;
            Client = client;
            _serializer = serializer ?? NewtonsoftApiClientSerializer.Instance;

            ConfigureClient(client, apiKey, tenantKey, configureTimeout);
        }

        public string UriService { get; }

        public HttpClient Client { get; }

        internal HttpContent CreateJsonContent<TModel>(TModel model)
        {
            return _serializer.CreateJsonContent(model);
        }

        protected async Task<TResult> Result<TResult>(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
                return await _serializer.DeserializeAsync<TResult>(response.Content).ConfigureAwait(false);

            throw new ApiException(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        }

        private static HttpClient CreateHttpClient(string baseUrl)
        {
            return new HttpClient { BaseAddress = new Uri(baseUrl) };
        }

        private static void ConfigureClient(HttpClient client, string apiKey, string tenantKey, bool configureTimeout)
        {
            if (configureTimeout)
            {
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                client.Timeout = new TimeSpan(0, 0, 1, 0);
            }
            else if (!client.DefaultRequestHeaders.Accept.Any(h => string.Equals(h.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)))
            {
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }

            if (apiKey != null)
            {
                client.DefaultRequestHeaders.Remove("ApiKey");
                client.DefaultRequestHeaders.Add("ApiKey", apiKey);
            }

            if (tenantKey != null)
            {
                client.DefaultRequestHeaders.Remove("TenantKey");
                client.DefaultRequestHeaders.Add("TenantKey", tenantKey);
            }
        }
    }
}
