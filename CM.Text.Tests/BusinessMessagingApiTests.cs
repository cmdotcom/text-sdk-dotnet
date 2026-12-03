using CM.Text.BusinessMessaging;
using CM.Text.BusinessMessaging.Model;
using CM.Text.BusinessMessaging.Model.MultiChannel;
using FluentAssertions;
using System.Net;
using System.Text.Json;

namespace CM.Text.Tests
{
    [TestClass]
    public class BusinessMessagingApiTests
    {
        [TestMethod]
        public void TestPostBody()
        {
            var guid = Guid.NewGuid();
            var message = "This is a unit test";
            var sender = "CM.com";
            var reference = "ReferenceForMeToFind";
            var number1 = "0031612345678";
            var number2 = "0031612345679";

            var data = BusinessMessagingApi.GetHttpPostBody(guid, message, sender,
                new[] {number1, number2}, reference);

            data.Should().NotBeNull();
            //Simple to check if all values survived our logic
            data.Should().Contain(guid.ToString());
            data.Should().Contain(message);
            data.Should().Contain(sender);
            data.Should().Contain(reference);
            data.Should().Contain(number1);
            data.Should().Contain(number2);
        }

        [TestMethod]
        public void TestRichPostBody()
        {
            var builder = new MessageBuilder("Message Text", "Sender_name", "Recipient_PhoneNumber");

            var mediaName = "cm.com icon";
            var mediaUri = "https://avatars3.githubusercontent.com/u/8234794";
            var mediaType = "image/png";

            builder
                .WithAllowedChannels(Channel.WhatsApp)
                .WithRichMessage(
                    new MediaMessage(
                        mediaName,
                        mediaUri,
                        mediaType
                    )
                );
            var message = builder.Build();

            Guid fakeApiKey = Guid.NewGuid();
            var data = BusinessMessagingApi.GetHttpPostBody(fakeApiKey, message);

            data.Should().NotBeNull();
            //Simple to check if all values survived our logic
            data.Should().Contain(fakeApiKey.ToString(), "the api key should be present in the body");
            data.Should().Contain(mediaName, "the media name needs to be sent");
            data.Should().Contain(mediaType, "the media type has to be sent");
            data.Should().Contain(mediaUri, "the media url has to be sent");
        }


        [TestMethod]
        public void TestResponseBody()
        {
            var guid = Guid.NewGuid();
            // Arrange
            string message = @"{
                ""messages"": [{
                    ""to"": ""0031612345678"",
                    ""parts"": 1,
                    ""status"": ""Accepted"",
                    ""reference"": ""test-reference-1"",
                    ""messageErrorCode"": 0,
                    ""messageDetails"": null
                }],
                ""details"": ""Created 1 message(s)"",
                ""errorCode"": 0
            }";


            var data = BusinessMessagingApi.GetTextApiResult(message, HttpStatusCode.OK);

            data.Should().NotBeNull();
            //Simple to check if all values survived our logic
            data.httpStatusCode.Should().Be(HttpStatusCode.OK);
            data.details.Should().NotBeNull();
            data.details.First().reference.Should().Be("test-reference-1");
            data.details.First().status.Should().Be("Accepted");
            data.details.First().to.Should().Be("0031612345678");
            data.details.First().parts.Should().Be(1);
            data.details.First().details.Should().BeNull();
        }

        [TestMethod]
        public void TestCallbackUrlPostBody()
        {
            var callbackUrl = "https://example.com/status-reports?id=123";
            var message = new MessageBuilder("Message Text", "Sender_name", "Recipient_PhoneNumber")
                .WithCallbackUrl(callbackUrl)
                .Build();

            var data = BusinessMessagingApi.GetHttpPostBody(Guid.NewGuid(), message);

            using var document = JsonDocument.Parse(data);
            var sentMessage = document.RootElement.GetProperty("messages").GetProperty("msg")[0];
            sentMessage.GetProperty("callbackUrl").GetString().Should().Be(callbackUrl);
        }

        [TestMethod]
        public void TestPostBodyWithoutCallbackUrl()
        {
            var message = new MessageBuilder("Message Text", "Sender_name", "Recipient_PhoneNumber").Build();

            var data = BusinessMessagingApi.GetHttpPostBody(Guid.NewGuid(), message);

            data.Should().NotContain("callbackUrl", "an unset callback URL should not be sent");
        }

        [TestMethod]
        public void TestErrorResponseBodyKeepsHttpStatusCode()
        {
            string message = @"{
                ""messages"": [],
                ""details"": ""No account found for the given authentication"",
                ""errorCode"": 101
            }";

            var data = BusinessMessagingApi.GetTextApiResult(message, HttpStatusCode.Unauthorized);

            data.httpStatusCode.Should().Be(HttpStatusCode.Unauthorized);
            data.statusCode.Should().Be(TextClientStatusCode.AuthenticationFailed);
            data.details.Should().BeEmpty();
        }

        [TestMethod]
        public void TestNonJsonErrorResponseBody()
        {
            var data = BusinessMessagingApi.GetTextApiResult("<html>Bad Gateway</html>", HttpStatusCode.BadGateway);

            data.httpStatusCode.Should().Be(HttpStatusCode.BadGateway);
            data.statusCode.Should().Be(TextClientStatusCode.Unknown);
            data.statusMessage.Should().Contain("502");
            data.details.Should().BeEmpty();
        }

        [TestMethod]
        public void TestNonJsonSuccessResponseBodyStillThrows()
        {
            var act = () => BusinessMessagingApi.GetTextApiResult("not json", HttpStatusCode.OK);

            act.Should().Throw<JsonException>();
        }

        [TestMethod]
        public async Task TestSendMessageReturnsHttpStatusCode()
        {
            var handler = new StubHttpMessageHandler(HttpStatusCode.ServiceUnavailable, "Service Unavailable");
            var client = new TextClient(Guid.NewGuid(), new HttpClient(handler), new Uri("https://localhost/v1.0/message"));
            var message = new MessageBuilder("Message Text", "Sender_name", "Recipient_PhoneNumber")
                .WithCallbackUrl("https://example.com/status-reports")
                .Build();

            var result = await client.SendMessageAsync(message);

            result.httpStatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            result.statusCode.Should().Be(TextClientStatusCode.Unknown);
            handler.LastRequestBody.Should().Contain("\"callbackUrl\":\"https://example.com/status-reports\"");
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _statusCode;
            private readonly string _content;

            public StubHttpMessageHandler(HttpStatusCode statusCode, string content)
            {
                _statusCode = statusCode;
                _content = content;
            }

            public string? LastRequestBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                LastRequestBody = request.Content == null
                    ? null
                    : await request.Content.ReadAsStringAsync(cancellationToken);

                return new HttpResponseMessage(_statusCode) { Content = new StringContent(_content) };
            }
        }
    }
}
