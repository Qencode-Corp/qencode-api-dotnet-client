using System;
using System.Linq;


namespace Qencode.Api.CSharp.Client.Helpers
{
    public static class StringParser
    {
        /// <summary>
        /// Turns the URL of a direct upload (https://.../upload_file/.../file_id) into tus:file_id.
        /// Any other source, such as a link to a video, is returned unchanged.
        /// </summary>
        public static string ConvertUploadUrlToTus(string source)
        {
            Uri uri;
            if (!Uri.TryCreate(source, UriKind.Absolute, out uri)
                || (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                return source;
            }

            var parts = uri.AbsolutePath.Trim('/').Split('/');
            var fileId = parts.Last();
            // An upload id has no file extension; a video link in a folder named upload_file does.
            var isUpload = parts.Take(parts.Length - 1).Contains("upload_file") && !fileId.Contains(".");
            return isUpload ? $"tus:{fileId}" : source;
        }

        /// <summary>
        /// Turns any URL into tus:last_path_part. Use it only for the URL of an uploaded file.
        /// </summary>
        public static string ConvertSourceToTus(string uriSource)
        {
            var uri = "";
            if (uriSource.IndexOf("tus:", StringComparison.Ordinal) == 0)
            {
                return uriSource;

            }
            else
            {
                var tusId = uriSource.Split('/').LastOrDefault();

                if (tusId != uriSource)
                {
                    uri = $"tus:{tusId}";
                }
                else
                {
                    uri = uriSource;
                }
            }

            return uri;
        }
    }
}
