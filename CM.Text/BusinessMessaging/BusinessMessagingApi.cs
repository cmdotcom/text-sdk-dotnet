using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using CM.Text.BusinessMessaging.Model;

namespace CM.Text.BusinessMessaging
{
    internal static class BusinessMessagingApi
    {
        /// <summary>
        ///     Gets the HTTP post body.
        /// </summary>
        /// <param name="apiKey">The API key.</param>
        /// <param name="messageText">The message text.</param>
        /// <param name="from">From.</param>
        /// <param name="to">To.</param>
        /// <param name="reference">The reference.</param>
        /// <returns></returns>
        internal static string GetHttpPostBody(
            Guid apiKey,
            string messageText,
            string from,
            IEnumerable<string> to,
            string reference)
        {
            var message = new MessageBuilder(messageText, from, to.ToArray()).WithReference(reference)
                .Build();
            return GetHttpPostBody(apiKey, message);
        }

        /// <summary>
        ///     Gets the HTTP post body.
        /// </summary>
        /// <param name="apiKey">The API key.</param>
        /// <param name="message">The message to send.</param>
        /// <returns></returns>
        internal static string GetHttpPostBody(Guid apiKey, Message message)
        {
            return JsonSerializer.Serialize(
                new
                {
                    messages = new Request.MessagesEnvelope
                    {
                        Authentication = new Request.Authentication {ProductToken = apiKey.ToString()},
                        Messages = new List<Message> {message}.ToArray()
                    }
                }
            );
        }

        /// <summary>
        ///     Transforms the BusinessMessageApi request result to TextClientResult.
        /// </summary>
        /// <param name="requestResultContent">Content of the request result.</param>
        /// <param name="httpStatusCode">HTTP status code of the request result.</param>
        /// <returns></returns>
        internal static TextClientResult GetTextApiResult(string requestResultContent, HttpStatusCode httpStatusCode)
        {
            HttpResponseBody deserializedResponse;
            try
            {
                deserializedResponse = JsonSerializer.Deserialize<HttpResponseBody>(requestResultContent);
            }
            catch (JsonException) when (!IsSuccessStatusCode(httpStatusCode))
            {
                // Error responses from proxies or load balancers in front of the gateway are often not JSON.
                deserializedResponse = null;
            }

            if (deserializedResponse == null)
            {
                return new TextClientResult
                {
                    statusMessage = $"Unexpected response from the gateway (HTTP {(int) httpStatusCode})",
                    statusCode = TextClientStatusCode.Unknown,
                    httpStatusCode = httpStatusCode,
                    details = Array.Empty<TextClientMessageDetail>()
                };
            }

            return new TextClientResult
            {
                statusMessage = deserializedResponse.details,
                statusCode = (TextClientStatusCode) deserializedResponse.errorCode,
                httpStatusCode = httpStatusCode,
                details = (deserializedResponse.messages ?? Array.Empty<ResponseMessageDetail>()).Select(
                        message => new TextClientMessageDetail
                        {
                            reference = message.reference,
                            status = message.status,
                            to = message.to,
                            parts = message.parts,
                            details = message.messageDetails
                        }
                    )
                    .ToArray()
            };
        }

        private static bool IsSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            return (int) httpStatusCode >= 200 && (int) httpStatusCode <= 299;
        }
    }
}
