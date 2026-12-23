using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Qencode.Api.CSharp.Client.Classes;
using Qencode.Api.CSharp.Client.Classes.CustomParams;
using Qencode.Api.CSharp.Client.Exceptions;
using Xunit;

namespace Qencode.Api.CSharp.Client.Tests
{
    public sealed class ClientTests : IDisposable
    {
        private readonly FakeApiServer server = new FakeApiServer();

        public void Dispose()
        {
            server.Dispose();
        }

        private QencodeApiClient NewClient()
        {
            return new QencodeApiClient("test-key-0000", server.BaseUrl);
        }

        [Fact]
        public void ConstructorGetsAccessToken()
        {
            var client = NewClient();

            Assert.Equal("session-1", client.AccessToken);
            Assert.Equal("POST", server.LastRequest.Method);
            Assert.Equal("/v1/access_token", server.LastRequest.Path);
            Assert.Equal("test-key-0000", server.LastRequest.Form["api_key"]);
            Assert.Equal("Qencode .NET API SDK 1.0", server.LastRequest.UserAgent);
        }

        [Fact]
        public void CreateTaskReturnsTokenAndUploadUrl()
        {
            var task = NewClient().CreateTask();

            Assert.Equal("session-1", server.LastRequest.Form["token"]);
            Assert.Equal("task-1", task.TaskToken);
            Assert.Equal(server.BaseUrl + "/v1/upload_file", task.UploadUrl);
        }

        [Fact]
        public void StartSendsProfileJob()
        {
            var task = NewClient().CreateTask();
            task.StartTime = 60.015;
            task.Duration = 10.5;
            task.OutputPathVariables.Add("SceneID", "17056");
            task.Start(new[] { "profile-1", "profile-2" }, "https://example.com/a.mp4", null, "a&b=c d");

            var form = server.LastRequest.Form;
            Assert.Equal("/v1/start_encode", server.LastRequest.Path);
            Assert.Equal("task-1", form["task_token"]);
            Assert.Equal("https://example.com/a.mp4", form["uri"]);
            Assert.Equal("profile-1,profile-2", form["profiles"]);
            Assert.Equal("60.015", form["start_time"]);
            Assert.Equal("10.5", form["duration"]);
            Assert.Equal("a&b=c d", form["payload"]);
            Assert.Equal("{\"SceneID\":\"17056\"}", form["output_path_variables"]);
        }

        [Fact]
        public void StartCustomSendsTypedParams()
        {
            var format = new Format { output = "advanced_hls", segment_duration = 6 };
            format.stream = new List<Stream> { new Stream { size = "1920x1080", audio_bitrate = 128 } };
            var parameters = new CustomTranscodingParams { callback_url = "https://example.com/callback" };
            parameters.format.Add(format);

            var task = NewClient().CreateTask();
            var started = task.StartCustom(parameters);

            Assert.Equal(server.BaseUrl + "/v1/status", started.status_url);
            Assert.Equal(server.BaseUrl + "/v1/status", task.StatusUrl);
            var query = (JObject)JObject.Parse(server.LastRequest.Form["query"])["query"];
            Assert.Equal("https://example.com/callback", (string)query["callback_url"]);
            var sent = (JObject)query["format"][0];
            Assert.Equal("advanced_hls", (string)sent["output"]);
            Assert.Equal(6, (int)sent["segment_duration"]);
            Assert.Equal("1920x1080", (string)sent["stream"][0]["size"]);
            Assert.False(sent.ContainsKey("destination"), "unset values are left out");
        }

        [Fact]
        public void GetStatusReadsTheTask()
        {
            var task = NewClient().CreateTask();
            task.StartCustom(new CustomTranscodingParams());
            server.Reply("status", "{\"error\": 0, \"statuses\": {\"task-1\": {\"status\": \"completed\", " +
                "\"percent\": 100, \"error\": 0, \"unknown_field\": 1, " +
                "\"videos\": [{\"url\": \"https://example.com/out.mp4\"}]}}}");

            var status = task.GetStatus();

            Assert.Equal("task-1", server.LastRequest.Form["task_tokens[]"]);
            Assert.Equal("completed", status.status);
            Assert.Equal(100f, status.percent);
            Assert.Equal("https://example.com/out.mp4", status.videos[0].url);
        }

        [Fact]
        public void ApiErrorBecomesQencodeApiException()
        {
            var task = NewClient().CreateTask();
            server.Reply("start_encode2", "{\"error\": 1, \"message\": \"Bad query\"}");

            var e = Assert.Throws<QencodeApiException>(() => task.StartCustom(new CustomTranscodingParams()));
            Assert.Equal("Bad query", e.Message);
        }

        [Fact]
        public void HttpErrorBecomesQencodeException()
        {
            var client = NewClient();

            Assert.Throws<QencodeException>(() => client.Request<Responses.QencodeApiResponse>("no_such_method", ""));
        }
    }
}
