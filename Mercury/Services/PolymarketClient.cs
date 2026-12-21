using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Mercury.Services;

public sealed class PolymarketClient
{
    private static readonly HttpClient Client = new();

    // Returns null if the event doesn't exist.
    public async Task<IReadOnlyList<MarketOption>?> GetMarketsAsync(string slug, CancellationToken cancellationToken)
    {
        var url = $"https://gamma-api.polymarket.com/events/slug/{Uri.EscapeDataString(slug)}";
        using var response = await Client.GetAsync(url, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadFromJsonAsync<EventDto>(cancellationToken);

        var result = new List<MarketOption>();
        if (data?.Markets is null)
        {
            return result;
        }

        foreach (var market in data.Markets)
        {
            var title = market.GroupItemTitle;
            if (string.IsNullOrWhiteSpace(title))
            {
                title = market.Question;
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                title = market.Id;
            }

            var outcomes = ParseArray(market.Outcomes);
            var prices = ParsePrices(market.OutcomePrices);
            result.Add(new MarketOption(market.Id, title, outcomes, prices, market.Active == true, market.Closed == true));
        }

        return result;
    }

    private static string[] ParseArray(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return Array.Empty<string>();
        }

        return JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
    }

    private static decimal[] ParsePrices(string? json)
    {
        var values = ParseArray(json);
        var result = new decimal[values.Length];

        for (var index = 0; index < values.Length; index++)
        {
            result[index] = decimal.Parse(values[index], NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        return result;
    }

    private sealed record EventDto(List<MarketDto>? Markets);

    private sealed record MarketDto(string Id, string? Question, string? GroupItemTitle, string? Outcomes, string? OutcomePrices, bool? Active, bool? Closed);
}

public sealed record MarketOption(string Id, string Title, IReadOnlyList<string> Outcomes, IReadOnlyList<decimal> Prices, bool IsActive, bool IsClosed);
