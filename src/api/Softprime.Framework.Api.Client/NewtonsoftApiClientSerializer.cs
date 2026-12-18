using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Softprime.Framework.Api.Client.Helpers;

namespace Softprime.Framework.Api.Client
{
    public sealed class NewtonsoftApiClientSerializer : IApiClientSerializer
    {
        public static NewtonsoftApiClientSerializer Instance { get; } = new NewtonsoftApiClientSerializer();

        public HttpContent CreateJsonContent<TModel>(TModel model)
        {
            var json = JsonConvert.SerializeObject(model);
            var stringContent = new StringContent(json);
            stringContent.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return stringContent;
        }

        public Task<TResult> DeserializeAsync<TResult>(HttpContent content)
        {
            return content.ReadAsAsync<TResult>();
        }
    }
}
