using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Qencode.Api.CSharp.Client.Classes;
using Xunit;

namespace Qencode.Api.CSharp.Client.Tests
{
    /// <summary>What the API receives as the video source.</summary>
    public sealed class SourceTests : IDisposable
    {
        private const string UploadUrl = "https://storage.example.com/v1/upload_file/task-1/0123456789abcdef";

        private readonly FakeApiServer server = new FakeApiServer();

        public void Dispose()
        {
            server.Dispose();
        }

        private TranscodingTask NewTask()
        {
            return new QencodeApiClient("test-key-0000", server.BaseUrl).CreateTask();
        }

        private string SentSource()
        {
            return (string)JObject.Parse(server.LastRequest.Form["query"])["query"]["source"];
        }

        [Theory]
        [InlineData("https://example.com/videos/bbb_30s.mp4")]
        [InlineData("http://example.com/bbb_30s.mp4")]
        [InlineData("https://example.com/video.mp4?signature=a/b&expires=1")]
        [InlineData("s3://s3.example.com/bucket/video.mp4")]
        [InlineData("ftp://user@example.com/video.mp4")]
        [InlineData("https://example.com/upload_file/video.mp4")]
        [InlineData("https://example.com/upload_file/folder/video.mp4")]
        [InlineData("https://example.com/get?from=/v1/upload_file/task-1/video.mp4")]
        [InlineData("tus:0123456789abcdef")]
        [InlineData("video.mp4")]
        public void NormalSourceIsSentUnchanged(string source)
        {
            NewTask().StartCustom(new CustomTranscodingParams { source = source });

            Assert.Equal(source, SentSource());
        }

        [Theory]
        [InlineData(UploadUrl)]
        [InlineData(UploadUrl + "/")]
        public void UploadUrlIsSentAsTus(string source)
        {
            NewTask().StartCustom(new CustomTranscodingParams { source = source });

            Assert.Equal("tus:0123456789abcdef", SentSource());
        }

        [Fact]
        public void SourceCanBeNull()
        {
            Assert.Null(new CustomTranscodingParams { source = null }.source);
        }

        [Theory]
        [InlineData("{\"source\": \"https://example.com/videos/a.mp4\", \"format\": []}")]
        [InlineData("{\"query\": {\"source\": \"https://example.com/videos/a.mp4\", \"format\": []}}")]
        public void SourceFromJsonIsSentUnchanged(string json)
        {
            NewTask().StartCustom(CustomTranscodingParams.FromJSON(json));

            Assert.Equal("https://example.com/videos/a.mp4", SentSource());
        }

        [Fact]
        public void DictionarySourceIsSentUnchanged()
        {
            NewTask().StartCustom(new Dictionary<string, object> { { "source", UploadUrl } });

            Assert.Equal(UploadUrl, SentSource());
        }

        [Fact]
        public async Task FileUploadGivesATusSource()
        {
            var path = Path.GetTempFileName();
            try
            {
                var content = new byte[] { 1, 2, 3, 4, 5 };
                File.WriteAllBytes(path, content);
                var task = NewTask();

                var upload = await TusTools.UploadAsync(new FileInfo(path), task.UploadUrl + "/" + task.TaskToken);

                Assert.Empty(upload.errors);
                Assert.Equal("Upload success", upload.status);
                Assert.Equal("tus:" + FakeApiServer.FileId, upload.url);
                Assert.Equal(content, server.Uploaded);

                task.StartCustom(new CustomTranscodingParams { source = upload.url });
                Assert.Equal("tus:" + FakeApiServer.FileId, SentSource());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task StreamUploadGivesATusSource()
        {
            var task = NewTask();

            var upload = await TusTools.UploadAsync(
                task.UploadUrl + "/" + task.TaskToken, new MemoryStream(new byte[] { 1, 2, 3 }));

            Assert.Empty(upload.errors);
            Assert.Equal("tus:" + FakeApiServer.FileId, upload.url);
        }
    }
}
