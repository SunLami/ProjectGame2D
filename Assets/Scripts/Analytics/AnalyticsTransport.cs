using System;
using System.Text;
using UnityEngine.Networking;

public enum AnalyticsSendResult
{
    Success,
    /// <summary>No network / timeout / 5xx: keep the batch and retry later.</summary>
    RetryLater,
    /// <summary>4xx: the batch itself is bad; drop it.</summary>
    Rejected
}

public interface IAnalyticsTransport
{
    /// <summary>POST a JSON body; onComplete is invoked exactly once on the main thread.</summary>
    void Post(string url, string jsonBody, Action<AnalyticsSendResult, string> onComplete);
}

public sealed class UnityWebRequestAnalyticsTransport : IAnalyticsTransport
{
    private const int TimeoutSeconds = 10;

    public void Post(string url, string jsonBody, Action<AnalyticsSendResult, string> onComplete)
    {
        UnityWebRequest request;
        try
        {
            request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds
            };
            request.SetRequestHeader("Content-Type", "application/json");
        }
        catch (Exception exception)
        {
            onComplete(AnalyticsSendResult.RetryLater, exception.Message);
            return;
        }

        request.SendWebRequest().completed += _ =>
        {
            AnalyticsSendResult result;
            if (request.result == UnityWebRequest.Result.Success)
                result = AnalyticsSendResult.Success;
            else if (request.result == UnityWebRequest.Result.ProtocolError && request.responseCode >= 400 && request.responseCode < 500)
                result = AnalyticsSendResult.Rejected;
            else
                result = AnalyticsSendResult.RetryLater;

            string body = request.downloadHandler?.text;
            string error = request.error;
            request.Dispose();
            onComplete(result, string.IsNullOrEmpty(error) ? body : error);
        };
    }
}
