
import asyncio
import json
import requests
import websockets
import ssl
import certifi

GAMMA_API = "https://gamma-api.polymarket.com"
WS_URL = "wss://ws-subscriptions-clob.polymarket.com/ws/market"


def parse_json_field(value):
    """Gamma sometimes returns arrays as JSON strings."""
    if isinstance(value, str):
        return json.loads(value)
    return value


def get_event_tokens(slug):
    url = f"{GAMMA_API}/events/slug/{slug}"

    response = requests.get(url, timeout=15)
    response.raise_for_status()

    event = response.json()

    print(f"\nEvent: {event.get('title')}")
    print(f"Event ID: {event.get('id')}")

    tokens = {}

    for market in event.get("markets", []):
        outcomes = parse_json_field(market.get("outcomes", "[]"))
        token_ids = parse_json_field(market.get("clobTokenIds", "[]"))

        print(f"\nMarket: {market.get('question')}")

        for outcome, token_id in zip(outcomes, token_ids):
            tokens[token_id] = outcome
            print(f"  {outcome}: {token_id}")

    if not tokens:
        raise ValueError("No CLOB token IDs found for this event.")

    return tokens


async def listen(tokens):
    ssl_context = ssl.create_default_context(cafile=certifi.where())

    async with websockets.connect(WS_URL, ssl=ssl_context) as ws:
        # Subscribe to all event outcome tokens
        await ws.send(json.dumps({
            "assets_ids": list(tokens.keys()),
            "type": "market"
        }))

        print("\nConnected to Polymarket WebSocket")
        print("Listening for real-time updates...\n")

        async def heartbeat():
            while True:
                await asyncio.sleep(10)
                await ws.send("PING")

        ping_task = asyncio.create_task(heartbeat())

        try:
            async for message in ws:
                if message == "PONG":
                    continue

                data = json.loads(message)

                # Some messages may contain multiple events
                messages = data if isinstance(data, list) else [data]

                for event in messages:
                    event_type = event.get("event_type")

                    if event_type == "book":
                        asset_id = event.get("asset_id")
                        outcome = tokens.get(asset_id, "Unknown")

                        print(
                            f"[BOOK] {outcome} | "
                            f"Bids: {event.get('bids')} | "
                            f"Asks: {event.get('asks')}"
                        )

                    elif event_type == "best_bid_ask":
                        asset_id = event.get("asset_id")
                        outcome = tokens.get(asset_id, "Unknown")

                        print(
                            f"[BEST BID/ASK] {outcome} | "
                            f"Bid: {event.get('best_bid')} | "
                            f"Ask: {event.get('best_ask')}"
                        )

                    elif event_type == "price_change":
                        for change in event.get("price_changes", []):
                            asset_id = change.get("asset_id")
                            outcome = tokens.get(asset_id, "Unknown")

                            print(
                                f"[PRICE CHANGE] {outcome} | "
                                f"Price: {change.get('price')} | "
                                f"Side: {change.get('side')} | "
                                f"Size: {change.get('size')} | "
                                f"Best Bid: {change.get('best_bid')} | "
                                f"Best Ask: {change.get('best_ask')}"
                            )

                    elif event_type == "last_trade_price":
                        asset_id = event.get("asset_id")
                        outcome = tokens.get(asset_id, "Unknown")

                        print(
                            f"[TRADE] {outcome} | "
                            f"Price: {event.get('price')} | "
                            f"Size: {event.get('size')}"
                        )

                    else:
                        print(f"[{event_type}] {event}")

        finally:
            ping_task.cancel()


async def main():
    slug = input("Enter Polymarket event slug: ").strip()

    try:
        tokens = get_event_tokens(slug)
        await listen(tokens)

    except KeyboardInterrupt:
        print("\nStopped.")

    except Exception as e:
        print(f"\nError: {e}")


if __name__ == "__main__":
    asyncio.run(main())
