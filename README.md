# Qencode API client for .NET

Create video transcoding jobs, upload files and check job status with the [Qencode API](https://docs.qencode.com).
Works with .NET Framework 4.6.1 or later and with current .NET versions.

## Start a job

```csharp
using System.Collections.Generic;
using Newtonsoft.Json;
using Qencode.Api.CSharp.Client;

var client = new QencodeApiClient("your_api_key");
var task = client.CreateTask();

var query = JsonConvert.DeserializeObject<Dictionary<string, object>>(@"{
  ""source"": ""https://your-server.com/video.mp4"",
  ""format"": [{ ""output"": ""mp4"", ""resolution"": 720, ""video_codec"": ""libx264"" }]
}");
task.StartCustom(query);
```

A dictionary sends every API parameter as you write it. `CustomTranscodingParams` offers typed settings for the common ones.

The folders in this repository hold more examples: a job from a JSON file, a saved profile, metadata and direct upload.

## Documentation

* [Getting started](https://docs.qencode.com/tutorials/transcoding/getting-started/)
* [Transcoding API reference](https://docs.qencode.com/api-reference/transcoding/)

## Licence

MIT
