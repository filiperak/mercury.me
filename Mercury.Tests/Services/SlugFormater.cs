
using Mercury.Services;
using NUnit.Framework;

namespace Mercury.Tests.Services;

[TestFixture]
public class SlugFormaterTests
{
    [TestCase("btc-updown-5m-123", "btc-updown-5m-123")]
    [TestCase("BTC-UPDOWN-5M-123", "btc-updown-5m-123")]
    [TestCase("simple-slug", "simple-slug")]
    [TestCase("abc123", "abc123")]
    [TestCase("  btc-updown-5m-123  ", "btc-updown-5m-123")]
    public void TryFormatSlug_ValidSlug_ReturnsFormattedSlug(
        string input,
        string expected)
    {
        // Act
        var result = SlugFormater.TryFormatSlug(
            input,
            out var slug);

       
        Assert.That(result, Is.True);
        Assert.That(slug, Is.EqualTo(expected));
    }

    [TestCase(
        "https://polymarket.com/event/btc-updown-5m-123",
        "btc-updown-5m-123")]
    [TestCase(
        "https://www.polymarket.com/event/btc-updown-5m-123",
        "btc-updown-5m-123")]
    [TestCase(
        "polymarket.com/event/btc-updown-5m-123",
        "btc-updown-5m-123")]
    [TestCase(
        "https://polymarket.com/market/btc-updown-5m-123",
        "btc-updown-5m-123")]
    public void TryFormatSlug_ValidUrl_ReturnsSlug(
        string input,
        string expected)
    {
        var result = SlugFormater.TryFormatSlug(
            input,
            out var slug);

       
        Assert.That(result, Is.True);
        Assert.That(slug, Is.EqualTo(expected));
    }

    [TestCase("btc updown 5m")]
    [TestCase("btc_updown_5m")]
    [TestCase("btc@updown")]
    [TestCase("-btc-updown")]
    [TestCase("btc-updown-")]
    [TestCase("btc--updown")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("https://google.com/event/something")]
    [TestCase("https://polymarket.com/invalid/something")]
    [TestCase("https://polymarket.com/event/")]
    [TestCase("https://polymarket.com/event/something/extra")]
    public void TryFormatSlug_InvalidInput_ReturnsFalse(
        string input)
    {
        var result = SlugFormater.TryFormatSlug(
            input,
            out var slug);

       
        Assert.That(result, Is.False);
        Assert.That(slug, Is.Empty);
    }

    [Test]
    public void TryFormatSlug_NullInput_ReturnsFalse()
    {
        var result = SlugFormater.TryFormatSlug(
            null,
            out var slug);

        Assert.That(result, Is.False);
        Assert.That(slug, Is.Empty);
    }

    [Test]
    public void FormatSlug_InvalidInput_ThrowsArgumentException()
    {
        const string input = "invalid slug!";

        Assert.Throws<ArgumentException>(
            () => SlugFormater.FormatSlug(input));
    }
}
