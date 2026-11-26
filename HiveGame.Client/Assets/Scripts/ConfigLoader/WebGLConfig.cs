using System;
using System.Collections.Generic;
using UnityEngine;

public class WebGlConfig
{
    private static string GetBaseUrl()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!string.IsNullOrEmpty(Application.absoluteURL) &&
            Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var uri))
        {
            return uri.GetLeftPart(UriPartial.Authority);
        }
#endif
        return "http://localhost:7200";
    }

    public static Dictionary<string, string> Datas
    {
        get
        {
            var baseUrl = GetBaseUrl();
            return new Dictionary<string, string>
            {
                { "HttpServiceUrl", $"{baseUrl}/token/token" },
                { "MatchmakingHubUrl", $"{baseUrl}/matchmakinghub" }
            };
        }
    }
}