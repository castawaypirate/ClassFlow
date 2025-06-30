using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System;
using Serilog;

namespace ClassFlow
{
    public class ApiService
    {
        private readonly IHttpClientFactory _clientFactory;
        private readonly HttpClient _httpClient;

        public ApiService(IHttpClientFactory clientFactory)
        {
            _clientFactory = clientFactory;
            _httpClient = _clientFactory.CreateClient("Default");
        }

        public virtual async Task<string?> UploadFileAsync(byte[] fileBytes, string fileName)
        {
            Log.Information("Attempting to upload file: {FileName}", fileName);
            using var content = new MultipartFormDataContent();
            content.Add(new ByteArrayContent(fileBytes), "file", fileName);
            var response = await _httpClient.PostAsync("/api/imageupload/upload", content);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning("File upload failed for {FileName} with status code {StatusCode}", fileName, response.StatusCode);
                return null;
            }
            var json = await response.Content.ReadAsStringAsync();
            var url = System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("url").GetString();
            Log.Information("File uploaded successfully: {FileName}, URL: {Url}", fileName, url);
            return url;
        }
    }
} 