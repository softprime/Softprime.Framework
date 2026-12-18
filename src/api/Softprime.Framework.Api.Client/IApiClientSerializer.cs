using System.Net.Http;
using System.Threading.Tasks;

namespace Softprime.Framework.Api.Client
{
    public interface IApiClientSerializer
    {
        HttpContent CreateJsonContent<TModel>(TModel model);

        Task<TResult> DeserializeAsync<TResult>(HttpContent content);
    }
}
