using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Qencode.Api.CSharp.Client.Tests
{
    public class RecordedRequest
    {
        public string Method;
        public string Path;
        public string UserAgent;
        public Dictionary<string, string> Form;
    }

    /// <summary>
    /// A small HTTP server on localhost that answers like the API, including direct upload,
    /// and records what the client sent.
    /// </summary>
    public sealed class FakeApiServer : IDisposable
    {
        public const string FileId = "0123456789abcdef";

        private readonly HttpListener listener;
        private readonly Dictionary<string, string> replies = new Dictionary<string, string>();
        private readonly List<RecordedRequest> requests = new List<RecordedRequest>();
        private readonly MemoryStream uploaded = new MemoryStream();
        private long uploadLength;

        public string BaseUrl { get; }

        public FakeApiServer()
        {
            BaseUrl = "http://localhost:" + FreePort();
            listener = new HttpListener();
            listener.Prefixes.Add(BaseUrl + "/");
            listener.Start();
            Reply("access_token", "{\"error\": 0, \"token\": \"session-1\", \"expire\": \"2030-08-02T13:42:23\"}");
            Reply("create_task", "{\"error\": 0, \"task_token\": \"task-1\", \"upload_url\": \"" + BaseUrl + "/v1/upload_file\"}");
            Reply("start_encode", "{\"error\": 0, \"status_url\": \"" + BaseUrl + "/v1/status\"}");
            Reply("start_encode2", "{\"error\": 0, \"status_url\": \"" + BaseUrl + "/v1/status\"}");
            Task.Run(Serve);
        }

        public void Reply(string method, string json)
        {
            lock (replies) replies["/v1/" + method] = json;
        }

        public RecordedRequest LastRequest
        {
            get { lock (requests) return requests[requests.Count - 1]; }
        }

        public byte[] Uploaded
        {
            get { lock (uploaded) return uploaded.ToArray(); }
        }

        public void Dispose()
        {
            listener.Close();
        }

        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        private async Task Serve()
        {
            while (true)
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (Exception) when (!listener.IsListening)
                {
                    return;
                }
                Handle(context);
            }
        }

        private void Handle(HttpListenerContext context)
        {
            // The client calls {url}/v1/method, so a url that ends with a slash gives a double slash.
            var path = context.Request.Url.AbsolutePath.Replace("//", "/");
            if (path.StartsWith("/v1/upload_file/"))
            {
                HandleUpload(context);
                return;
            }

            string body;
            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                body = reader.ReadToEnd();
            }
            lock (requests)
            {
                requests.Add(new RecordedRequest
                {
                    Method = context.Request.HttpMethod,
                    Path = path,
                    UserAgent = context.Request.UserAgent,
                    Form = ParseForm(body)
                });
            }

            string reply;
            lock (replies)
            {
                if (!replies.TryGetValue(path, out reply))
                {
                    context.Response.StatusCode = 404;
                    reply = "";
                }
            }
            var bytes = Encoding.UTF8.GetBytes(reply);
            context.Response.ContentType = "application/json";
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }

        /// <summary>The parts of the tus protocol that an upload uses.</summary>
        private void HandleUpload(HttpListenerContext context)
        {
            var response = context.Response;
            response.AddHeader("Tus-Resumable", "1.0.0");
            lock (uploaded)
            {
                switch (context.Request.HttpMethod)
                {
                    case "POST":
                        uploadLength = long.Parse(context.Request.Headers["Upload-Length"]);
                        response.StatusCode = 201;
                        response.AddHeader("Location", context.Request.Url.AbsoluteUri.TrimEnd('/') + "/" + FileId);
                        break;
                    case "HEAD":
                        response.StatusCode = 200;
                        response.AddHeader("Upload-Length", uploadLength.ToString());
                        response.AddHeader("Upload-Offset", uploaded.Length.ToString());
                        break;
                    case "PATCH":
                        context.Request.InputStream.CopyTo(uploaded);
                        response.StatusCode = 204;
                        response.AddHeader("Upload-Offset", uploaded.Length.ToString());
                        break;
                    default:
                        response.StatusCode = 405;
                        break;
                }
            }
            response.Close();
        }

        private static Dictionary<string, string> ParseForm(string body)
        {
            var form = new Dictionary<string, string>();
            foreach (var pair in body.Split('&'))
            {
                var eq = pair.IndexOf('=');
                if (eq > 0)
                {
                    form[Uri.UnescapeDataString(pair.Substring(0, eq))] = Uri.UnescapeDataString(pair.Substring(eq + 1));
                }
            }
            return form;
        }
    }
}
