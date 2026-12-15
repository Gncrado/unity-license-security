using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace SlappyBird
{
    internal sealed class ServerApi
    {
        private const string DefaultUrl = "https://localhost:7210";
        private readonly string baseUrl;

        public ServerApi()
        {
            string configuredUrl = Environment.GetEnvironmentVariable("SLAPPYBIRD_API_URL");
            string url = string.IsNullOrWhiteSpace(configuredUrl) ? DefaultUrl : configuredUrl.Trim();
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri endpoint) &&
                endpoint.Scheme == Uri.UriSchemeHttps && endpoint.UserInfo.Length == 0 &&
                endpoint.Query.Length == 0 && endpoint.Fragment.Length == 0)
            {
                baseUrl = endpoint.AbsoluteUri.TrimEnd('/');
            }
        }

        public bool IsConfigured => baseUrl != null;

        public UnityWebRequest Login(string username, string password)
        {
            var credentials = new Credentials { username = username, password = password };
            UnityWebRequest request = Post("/api/auth/login");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(credentials)));
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }

        public UnityWebRequest StartGame(string token)
        {
            UnityWebRequest request = Post("/api/game/start");
            request.SetRequestHeader("Authorization", "Bearer " + token);
            return request;
        }

        public static T Read<T>(UnityWebRequest request) where T : class
        {
            if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<T>(request.downloadHandler.text);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private UnityWebRequest Post(string path)
        {
            return new UnityWebRequest(baseUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                redirectLimit = 0,
                timeout = 10
            };
        }

        [Serializable]
        private sealed class Credentials
        {
            public string username;
            public string password;
        }

        [Serializable]
        internal sealed class LoginReply
        {
            public string token = null;
            public string tokenType = null;
            public int expiresIn = 0;
        }

        [Serializable]
        internal sealed class SessionReply
        {
            public string sessionId = null;
        }
    }
}
