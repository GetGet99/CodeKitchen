using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.FE.Gallery;
using CodeKitchen.FE.State;
using Xunit;

namespace CodeKitchen.FE.Tests;

public class GalleryLaunchOptionsTests
{
    [Theory]
    [InlineData("--gallery")]
    public void BareFlagEnablesOverview(string arg)
    {
        var options = GalleryLaunchOptions.Parse([arg], null);
        Assert.True(options.IsGallery);
        Assert.Equal(GallerySectionId.Overview, options.Section);
        Assert.Null(options.UnknownSection);
    }

    [Theory]
    [InlineData("--gallery=chat", GallerySectionId.Chat)]
    [InlineData("--gallery=CHAT", GallerySectionId.Chat)]
    [InlineData("--gallery=benches", GallerySectionId.Benches)]
    [InlineData("--gallery=terminals", GallerySectionId.Terminals)]
    public void EqualsFormSelectsSection(string arg, GallerySectionId expected)
    {
        var options = GalleryLaunchOptions.Parse([arg], null);
        Assert.True(options.IsGallery);
        Assert.Equal(expected, options.Section);
    }

    [Theory]
    [InlineData("feedback", GallerySectionId.Feedback)]
    [InlineData("shared", GallerySectionId.Shared)]
    public void SpaceFormSelectsSection(string token, GallerySectionId expected)
    {
        var options = GalleryLaunchOptions.Parse(["--gallery", token], null);
        Assert.True(options.IsGallery);
        Assert.Equal(expected, options.Section);
    }

    [Fact]
    public void SpaceFormDoesNotConsumeFlagLikeArgument()
    {
        var options = GalleryLaunchOptions.Parse(["--gallery", "--other"], null);
        Assert.True(options.IsGallery);
        Assert.Equal(GallerySectionId.Overview, options.Section);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData(" 1 ")]
    public void EnvironmentEnableValuesOpenOverview(string value)
    {
        var options = GalleryLaunchOptions.Parse([], value);
        Assert.True(options.IsGallery);
        Assert.Equal(GallerySectionId.Overview, options.Section);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData("no")]
    [InlineData("off")]
    [InlineData(" OFF ")]
    public void EnvironmentDisableValuesKeepNormalLaunch(string value)
    {
        var options = GalleryLaunchOptions.Parse([], value);
        Assert.False(options.IsGallery);
    }

    [Fact]
    public void EnvironmentSectionIsUsedWhenCommandLineNamesNone()
    {
        var options = GalleryLaunchOptions.Parse(["--gallery"], "orders");
        Assert.Equal(GallerySectionId.Orders, options.Section);
    }

    [Fact]
    public void CommandLineSectionWinsOverEnvironmentSection()
    {
        var options = GalleryLaunchOptions.Parse(["--gallery=chat"], "benches");
        Assert.Equal(GallerySectionId.Chat, options.Section);
    }

    [Theory]
    [InlineData("--gallery=off")]
    [InlineData("--gallery=false")]
    [InlineData("--gallery=0")]
    public void CommandLineDisableOverridesEnablingEnvironment(string arg)
    {
        var options = GalleryLaunchOptions.Parse([arg], "1");
        Assert.False(options.IsGallery);
    }

    [Fact]
    public void SpaceFormDisableOverridesEnvironment()
    {
        Assert.False(GalleryLaunchOptions.Parse(["--gallery", "off"], "chat").IsGallery);
    }

    [Fact]
    public void UnknownSectionOpensOverviewAndPreservesToken()
    {
        var fromCommandLine = GalleryLaunchOptions.Parse(["--gallery=banana"], null);
        Assert.True(fromCommandLine.IsGallery);
        Assert.Equal(GallerySectionId.Overview, fromCommandLine.Section);
        Assert.Equal("banana", fromCommandLine.UnknownSection);

        var fromEnvironment = GalleryLaunchOptions.Parse([], "banana");
        Assert.True(fromEnvironment.IsGallery);
        Assert.Equal("banana", fromEnvironment.UnknownSection);
    }

    [Fact]
    public void UnrelatedArgumentsAreIgnored()
    {
        Assert.False(GalleryLaunchOptions.Parse(["/some/folder", "--other"], null).IsGallery);
        var options = GalleryLaunchOptions.Parse(["/some/folder", "--gallery"], null);
        Assert.True(options.IsGallery);
    }

    [Fact]
    public void NoSwitchesIsDisabled()
    {
        Assert.False(GalleryLaunchOptions.Parse([], null).IsGallery);
        Assert.False(GalleryLaunchOptions.Parse([], "").IsGallery);
    }
}

public class GallerySampleDataTests
{
    [Fact]
    public void OrderMatrixCoversEveryStatus()
    {
        var statuses = GallerySampleData.OrderCardsByStatus().Select(card => card.Status).ToHashSet();
        Assert.Equal(Enum.GetValues<OrderStatus>().ToHashSet(), statuses);
    }

    [Fact]
    public void ChatStatusMatrixCoversEveryActivityPlusUnavailableVariant()
    {
        var activities = GallerySampleData.ChatStatuses().Select(status => status.Activity).ToHashSet();
        Assert.Equal(Enum.GetValues<OrderChatActivity>().ToHashSet(), activities);
        Assert.All(GallerySampleData.ChatStatuses(), status => Assert.False(status.HasUnavailableSession));
        Assert.True(GallerySampleData.UnavailableChatStatus().HasUnavailableSession);
    }

    [Fact]
    public void BenchMatrixCrossesEveryStateWithEveryHealth()
    {
        var benches = GallerySampleData.Benches();
        foreach (var state in Enum.GetValues<BenchState>())
        {
            foreach (var health in Enum.GetValues<BenchHealth>())
            {
                Assert.Contains(benches, bench => bench.State == state && bench.Health == health);
            }
        }

        Assert.Contains(benches, bench => bench.OrderNumber is not null);
        Assert.Contains(benches, bench => bench.OrderNumber is null);
    }

    [Fact]
    public void CapacitiesCoverBelowWarningAtWarningAndMaximum()
    {
        var capacities = GallerySampleData.Capacities();
        Assert.Contains(capacities, capacity => capacity.OwnedBenches < capacity.WarningLimit);
        Assert.Contains(capacities, capacity => capacity.OwnedBenches == capacity.WarningLimit);
        Assert.Contains(capacities, capacity => capacity.OwnedBenches == capacity.MaxLimit);
    }

    [Fact]
    public void ToolMatrixCrossesEveryKindWithEveryStatus()
    {
        var tools = GallerySampleData.ToolActivities();
        Assert.Equal(
            Enum.GetValues<ChatToolKind>().Length * Enum.GetValues<ChatToolStatus>().Length,
            tools.Count);
        foreach (var kind in Enum.GetValues<ChatToolKind>())
        {
            foreach (var status in Enum.GetValues<ChatToolStatus>())
            {
                Assert.Contains(tools, tool => tool.Kind == kind && tool.Status == status);
            }
        }

        Assert.Contains(tools, tool => tool.Status == ChatToolStatus.Failed && tool.DisplayContent is not null);
        Assert.Contains(tools, tool => tool.Summary is not null && tool.DisplayContent is null);
        Assert.Contains(tools, tool => tool.Summary is null && tool.DisplayContent is null);
        Assert.Contains(tools, tool => tool.Title is not null && tool.ToolName is null);
        Assert.Contains(tools, tool => tool.Title is null && tool.ToolName is not null);
        Assert.Contains(tools, tool => tool.Title is null && tool.ToolName is null);
        Assert.Contains(tools, tool => tool.Kind == ChatToolKind.Execute && tool.DisplayContent is not null && tool.DisplayContent.Length > 100);
    }

    [Fact]
    public void SessionStatusSamplesCoverEveryChatSessionStatus()
    {
        var statuses = GallerySampleData.SessionStatusSamples().Select(session => session.Status).ToHashSet();
        Assert.Equal(Enum.GetValues<ChatSessionStatus>().ToHashSet(), statuses);
    }

    [Fact]
    public void SampleDataIsDeterministicAndFake()
    {
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), GallerySampleData.SampleTime);
        Assert.All(GallerySampleData.Benches(), bench => Assert.Contains("gallery", bench.Path));
        Assert.All(GallerySampleData.ActiveCards(), card => Assert.Equal(GallerySampleData.SampleTime, card.CreatedAt));
        Assert.All(
            GallerySampleData.OrderCardsByStatus(),
            card => Assert.StartsWith("Gallery order", card.Title));
        Assert.Equal(GallerySampleData.ToolActivities()[0].ToolCallId, GallerySampleData.ToolActivities()[0].ToolCallId);
    }

    [Fact]
    public void TranscriptExercisesMessagesToolsPermissionsAndQuestions()
    {
        var transcript = GallerySampleData.CreateTranscript();
        Assert.Contains(transcript.Items.OfType<ChatTextItem>(), message => message.SpeakerName == "You");
        Assert.Contains(transcript.Items.OfType<ChatTextItem>(), message => message.SpeakerName == "Agent");
        Assert.Contains(transcript.Items.OfType<ChatTurnItem>(), turn => turn.Status == ChatTurnStatus.Completed);
        Assert.Contains(transcript.Items.OfType<ChatToolItem>(), item => item.Activity.ToolCallId == "gallery-transcript-tool");
        Assert.Single(transcript.Items.OfType<ChatPermissionItem>());
        Assert.Single(transcript.Items.OfType<ChatQuestionItem>());
    }

    [Fact]
    public void CapabilityGateIsShownBothWays()
    {
        Assert.True(GallerySampleData.SessionSummary(true).Capabilities.AgentConfigurationOptions);
        Assert.False(GallerySampleData.SessionSummary(false).Capabilities.AgentConfigurationOptions);
    }
}
