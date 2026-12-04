using Gravebound.Combat;
using Xunit;

namespace Gravebound.Tests;

public class ResourceComponentTests
{
    [Fact]
    public void TryConsume_SufficientResource_DeductsAndReturnsTrue()
    {
        var resource = new ResourceComponent.ResourceState(100.0f, 12.0f);

        Assert.True(resource.TryConsume(25.0f));
        Assert.Equal(75.0f, resource.CurrentResource, 3);
    }

    [Fact]
    public void TryConsume_InsufficientResource_ReturnsFalseAndPreservesResource()
    {
        var resource = new ResourceComponent.ResourceState(100.0f, 12.0f);
        Assert.True(resource.TryConsume(90.0f));

        Assert.False(resource.TryConsume(25.0f));
        Assert.Equal(10.0f, resource.CurrentResource, 3);
    }

    [Fact]
    public void TryConsume_Zero_ReturnsTrueWithoutChangingResource()
    {
        var resource = new ResourceComponent.ResourceState(50.0f, 10.0f);
        resource.TryConsume(20.0f);

        Assert.True(resource.TryConsume(0.0f));
        Assert.Equal(30.0f, resource.CurrentResource, 3);
    }

    [Theory]
    [InlineData(-5.0f)]
    [InlineData(float.NaN)]
    public void TryConsume_NegativeOrNaN_ReturnsFalse(float invalidAmount)
    {
        var resource = new ResourceComponent.ResourceState(100.0f, 10.0f);

        Assert.False(resource.TryConsume(invalidAmount));
        Assert.Equal(100.0f, resource.CurrentResource, 3);
    }

    [Fact]
    public void TickRegen_RestoresOverTimeAndClampsAtMax()
    {
        var resource = new ResourceComponent.ResourceState(100.0f, 12.0f);
        resource.TryConsume(20.0f); // 80

        Assert.True(resource.TickRegen(1.0f)); // 92
        Assert.Equal(92.0f, resource.CurrentResource, 3);

        Assert.True(resource.TickRegen(2.0f)); // clamped to 100
        Assert.Equal(100.0f, resource.CurrentResource, 3);

        Assert.False(resource.TickRegen(1.0f)); // already full
    }

    [Fact]
    public void ResetResource_RestoresFullResource()
    {
        var resource = new ResourceComponent.ResourceState(100.0f, 0.0f);
        resource.TryConsume(60.0f);

        resource.ResetResource();
        Assert.Equal(100.0f, resource.CurrentResource, 3);
    }
}
