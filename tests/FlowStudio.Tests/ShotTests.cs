using FlowStudio.Application;
using FlowStudio.Domain;
using Xunit;

public class ShotTests
{
    [Theory]
    [InlineData(false, ShotStatus.Pending)]
    [InlineData(true, ShotStatus.NeedsReview)]
    public void Failure_is_retried_only_before_submission(bool submitted, ShotStatus expected)
    {
        var shot = new Shot(0, 8, MediaType.Video, "test");
        shot.Begin();
        shot.Fail("x", submitted);
        Assert.Equal(expected, shot.Status);
    }

    [Fact]
    public void Csv_keeps_commas_inside_quotes()
    {
        var shot = Assert.Single(TimelineCsv.Parse(["start,end,type,prompt", "0,8,video,\"a, b\""]));
        Assert.Equal("a, b", shot.Prompt);
    }
}
