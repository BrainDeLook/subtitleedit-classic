using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.Settings;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic;

namespace Classic54Tests;

public sealed class Classic55Rc3Tests
{
    [Fact]
    public void AmazonPrimaryItemsTakePrecedenceOverSegmentAlternatives()
    {
        var format = new AwsTranscribeJson();
        var subtitle = new Subtitle();
        format.LoadSubtitle(subtitle, new List<string>
        {
            "{\"results\":{\"segments\":[{\"alternatives\":[{\"items\":[{\"start_time\":0.2,\"end_time\":0.4,\"alternatives\":[{\"content\":\"Alternative\"}]}]}]}],\"items\":[{\"start_time\":0.3,\"end_time\":0.5,\"alternatives\":[{\"content\":\"Primary\"}]}]}}",
        }, "result.json");
        Assert.Equal("Primary", subtitle.Paragraphs.Single().Text);
        Assert.Equal(300d, subtitle.Paragraphs.Single().StartTime.TotalMilliseconds);
    }

    [Fact]
    public void ProfileKeepsBothGapUnitsAndFrameModeTracksTheRate()
    {
        var profile = new RulesProfile { Name = "Two frames", MinimumFramesBetweenLines = 2, MinimumMillisecondsBetweenLines = 73 };
        var roundTrip = RulesProfile.Deserialize(RulesProfile.Serialize(new List<RulesProfile> { profile })).Single();
        Assert.Equal(2, roundTrip.MinimumFramesBetweenLines.GetValueOrDefault());
        Assert.Equal(73, roundTrip.MinimumMillisecondsBetweenLines);
        var general = new GeneralSettings { MinimumMillisecondsBetweenLines = 73, MinimumFramesBetweenLines = 2 };
        Assert.Equal(73, general.MinimumMillisecondsBetweenLines);
        general.UseTimeFormatHHMMSSFF = true;
        general.CurrentFrameRate = 25;
        Assert.Equal(80, general.MinimumMillisecondsBetweenLines);
        general.CurrentFrameRate = 50;
        Assert.Equal(40, general.MinimumMillisecondsBetweenLines);
    }

    [Fact]
    public async Task BusyResponseRetriesSameRequestUntilServerIsAvailable()
    {
        using var server = new BusyHandler();
        using var client = new ClassicAiClient(new ClassicAiSettings().Api, server);
        var messages = new JArray(new JObject { ["role"] = "user", ["content"] = "example" });
        Assert.Equal("Translated", await client.ChatAsync(messages, false, CancellationToken.None));
        Assert.Equal(4, server.Bodies.Count);
        Assert.Equal(1, server.Bodies.Distinct().Count());
    }

    private sealed class BusyHandler : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new List<string>();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content.ReadAsStringAsync());
            if (Bodies.Count < 4)
            {
                var response = new HttpResponseMessage(Bodies.Count == 1 ? (HttpStatusCode)429 : HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("{}")
                };
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return response;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"Translated\"}}]}")
            };
        }
    }
}
