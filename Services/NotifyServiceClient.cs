using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using eAccountNoteService.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace eAccountNoteService.Services;

/// <summary>
/// HTTP client for delegating email and SMS delivery to the internal NotifyService microservice.
/// </summary>
public class NotifyServiceClient
{
    private static readonly SemaphoreSlim TokenLock = new(1, 1);
    private static string? _cachedToken;
    private static DateTime _tokenExpiresAtUtc = DateTime.MinValue;

    private readonly HttpClient _httpClient;
    private readonly ILogger<NotifyServiceClient> _logger;
    private readonly string _baseUrl;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _staticBearerToken;

    public NotifyServiceClient(HttpClient httpClient, IConfiguration configuration, ILogger<NotifyServiceClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;

        var section = configuration.GetSection("NotifyService");
        var rawBaseUrl = section["BaseUrl"];
        if (string.IsNullOrWhiteSpace(rawBaseUrl))
        {
            rawBaseUrl = configuration["AppSettings:NotifyServiceUrl"];
        }
        _baseUrl = string.IsNullOrWhiteSpace(rawBaseUrl)
            ? "http://127.0.0.1:5080"
            : rawBaseUrl.TrimEnd('/');

        _clientId = section["ClientId"] ?? string.Empty;
        _clientSecret = section["ClientSecret"] ?? string.Empty;
        _staticBearerToken = section["BearerToken"] ?? string.Empty;
    }

    public Task<bool> SendEmailAsync(string toEmail, string subject, string body, bool isHtml = false)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
        {
            _logger.LogWarning("NotifyServiceClient.SendEmailAsync skipped: recipient email is empty.");
            return Task.FromResult(false);
        }

        return PostAsync("/api/email/send", new
        {
            to = toEmail,
            subject,
            body,
            isHtml
        });
    }

    public Task<bool> SendSmsAsync(string mobileNo, string message, string? variablesValues = null)
    {
        return PostAsync("/api/sms/send", new
        {
            mobileNo,
            message,
            variablesValues
        });
    }

    public Task<bool> SendLoginOtpAsync(string mobileNo, string otp)
    {
        return PostAsync("/api/sms/login-otp", new
        {
            mobileNo,
            otp
        });
    }

    public Task<bool> SendMobileVerificationAsync(string mobileNo, string verificationCode)
    {
        return PostAsync("/api/sms/mobile-verification", new
        {
            mobileNo,
            verificationCode
        });
    }

    public Task<bool> SendPasswordOtpAsync(string mobileNo, string otp)
    {
        return PostAsync("/api/sms/password-otp", new
        {
            mobileNo,
            otp
        });
    }

    public Task<bool> SendMobileConfOtpAsync(string mobileNo, string otp)
    {
        return PostAsync("/api/sms/mobile-conf-otp", new
        {
            mobileNo,
            otp
        });
    }

    public Task<bool> SendAccountRegistrationSmsAsync(string mobileNo, string userId, string password)
    {
        return PostAsync("/api/sms/account-registration", new
        {
            mobileNo,
            userId,
            password
        });
    }

    public Task<bool> SendAccountCreationSmsAsync(string mobileNo, string accountName, string userId, string password)
    {
        return PostAsync("/api/sms/account-creation", new
        {
            mobileNo,
            accountName,
            userId,
            password
        });
    }

    public Task<bool> SendGeneralSmsAsync(string mobileNo, string accountName, string smsType, string smsPart1, string smsPart2 = "")
    {
        return PostAsync("/api/sms/general", new
        {
            mobileNo,
            accountName,
            smsType,
            smsPart1,
            smsPart2
        });
    }

    public Task<(ServerResponse Response, int StatusCode)> SendDemoRequestAsync(DemoRequest request)
    {
        return PostWithResultAsync("/api/email/demo-request", new
        {
            name = request.Name,
            phone = request.Phone,
            email = request.Email,
            useCaseType = request.UseCaseType,
            otherUseCase = request.OtherUseCase,
            address = request.Address,
            message = request.Message,
            source = request.Source
        });
    }

    private async Task<bool> PostAsync(string path, object payload)
    {
        var (result, _) = await PostWithResultAsync(path, payload);
        return result.IsSuccess;
    }

    private async Task<(ServerResponse Response, int StatusCode)> PostWithResultAsync(string path, object payload)
    {
        try
        {
            var token = await GetAccessTokenAsync(forceRefresh: false);
            var response = await SendAuthorizedPostAsync(path, payload, token);

            if (response.StatusCode == HttpStatusCode.Unauthorized && string.IsNullOrWhiteSpace(_staticBearerToken))
            {
                response.Dispose();
                token = await GetAccessTokenAsync(forceRefresh: true);
                response = await SendAuthorizedPostAsync(path, payload, token);
            }

            using (response)
            {
                var statusCode = (int)response.StatusCode;
                var content = await response.Content.ReadAsStringAsync();

                if (!string.IsNullOrWhiteSpace(content))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(content);
                        var root = doc.RootElement;
                        if (root.TryGetProperty("IsSuccess", out var isSuccessProp))
                        {
                            var isSuccess = isSuccessProp.GetBoolean();
                            var err = root.TryGetProperty("Error", out var errProp) ? (errProp.GetString() ?? string.Empty) : string.Empty;
                            object? data = root.TryGetProperty("Data", out var dataProp)
                                ? JsonSerializer.Deserialize<object>(dataProp.GetRawText())
                                : null;

                            if (!response.IsSuccessStatusCode || !isSuccess)
                            {
                                _logger.LogError("NotifyService {Path} failed (HTTP {StatusCode}): {Error}", path, statusCode, string.IsNullOrEmpty(err) ? content : err);
                            }

                            return (new ServerResponse
                            {
                                IsSuccess = response.IsSuccessStatusCode && isSuccess,
                                Error = err,
                                Data = data
                            }, response.IsSuccessStatusCode ? StatusCodes.Status200OK : statusCode);
                        }
                    }
                    catch (JsonException)
                    {
                        // Non-JSON response falls through to status-based handling below.
                    }
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("NotifyService {Path} failed with HTTP {StatusCode}: {Body}", path, statusCode, content);
                    return (new ServerResponse
                    {
                        IsSuccess = false,
                        Error = "Notification service request failed."
                    }, statusCode);
                }

                return (new ServerResponse { IsSuccess = true }, StatusCodes.Status200OK);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling NotifyService endpoint {Path}", path);
            return (new ServerResponse
            {
                IsSuccess = false,
                Error = "Failed to connect to notification service."
            }, StatusCodes.Status500InternalServerError);
        }
    }

    private async Task<HttpResponseMessage> SendAuthorizedPostAsync(string path, object payload, string? bearerToken)
    {
        var json = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{path}")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        return await _httpClient.SendAsync(request);
    }

    private async Task<string?> GetAccessTokenAsync(bool forceRefresh)
    {
        if (!string.IsNullOrWhiteSpace(_staticBearerToken))
        {
            return _staticBearerToken;
        }

        if (string.IsNullOrWhiteSpace(_clientId) || string.IsNullOrWhiteSpace(_clientSecret))
        {
            return null;
        }

        if (!forceRefresh && !string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _tokenExpiresAtUtc)
        {
            return _cachedToken;
        }

        await TokenLock.WaitAsync();
        try
        {
            if (!forceRefresh && !string.IsNullOrEmpty(_cachedToken) && DateTime.UtcNow < _tokenExpiresAtUtc)
            {
                return _cachedToken;
            }

            var tokenPayload = JsonSerializer.Serialize(new
            {
                clientId = _clientId,
                clientSecret = _clientSecret
            });

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/Token")
            {
                Content = new StringContent(tokenPayload, Encoding.UTF8, "application/json")
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("NotifyService /Token failed with HTTP {StatusCode}: {Body}", (int)response.StatusCode, body);
                _cachedToken = null;
                _tokenExpiresAtUtc = DateTime.MinValue;
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            var accessToken = doc.RootElement.TryGetProperty("access_token", out var tokProp) ? tokProp.GetString() : null;
            var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var expProp) && expProp.TryGetInt64(out var sec) ? sec : 3600;

            if (string.IsNullOrWhiteSpace(accessToken))
            {
                _logger.LogError("NotifyService /Token response did not include access_token.");
                return null;
            }

            _cachedToken = accessToken;
            _tokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(Math.Max(expiresIn - 60, 30));
            return _cachedToken;
        }
        finally
        {
            TokenLock.Release();
        }
    }
}
