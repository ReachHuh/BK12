using _bk12.Models.Payment;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace _bk12.Services.Payment
{
    public class BakongService
    {
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;

        public BakongService(
            IConfiguration configuration,
            HttpClient httpClient)
        {
            _httpClient = httpClient;
            _configuration = configuration;

            string? baseUrl = _configuration["Bakong:BaseUrl"];
            string? token = _configuration["Bakong:Token"];

            if (string.IsNullOrWhiteSpace(baseUrl) ||
                string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "Bakong configuration is missing."
                );
            }

            _httpClient.BaseAddress =
                new Uri(baseUrl.TrimEnd('/') + "/");

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        public async Task<(
            BakongTransaction? Transaction,
            string RequestJson,
            string ResponseJson,
            int HttpStatus)>
            CheckTransaction(string md5)
        {
            if (string.IsNullOrWhiteSpace(md5))
                throw new ArgumentException("MD5 is required.", nameof(md5)
                );

            var requestBody = new { md5 };
            string requestJson = JsonSerializer.Serialize(requestBody);

            using var content = new StringContent(
                requestJson,
                Encoding.UTF8,
                "application/json"
            );

            using var response = await _httpClient.PostAsync(
                "v1/check_transaction_by_md5",
                content
            );

            string responseJson =
                await response.Content.ReadAsStringAsync();

            BakongTransaction? transaction = null;

            try
            {
                transaction = JsonSerializer.Deserialize<BakongTransaction>(
                    responseJson
                );
            }
            catch (JsonException)
            {
                // Response could not be deserialized.
            }

            return (
                transaction,
                requestJson,
                responseJson,
                (int)response.StatusCode
            );
        }
    }
}
