# Market alert bot

![bot banner](./assets/alert-bot-banner.jpeg)

## Overview & Features

Mercury is a Telegram bot that helps users monitor Polymarket markets and receive notifications when an outcome's price reaches a chosen threshold.

Users can start an alert through a guided Telegram conversation: select a Polymarket event, market, and outcome, choose whether the price should move above or below a target, enter the target percentage, and confirm. Mercury monitors saved alerts and removes them after they trigger or their market closes.

### Features

- Guided `/alert` flow with Telegram inline buttons
- Polymarket event, market, and outcome selection
- Above/below price-threshold alerts
- PostgreSQL persistence for saved alerts
- Automatic alert checks and Telegram notifications
- Automatic removal after triggering or market closure

## Getting Started

### Tech stack

- [.NET 10](https://dotnet.microsoft.com/) worker application
- Telegram Bot API with `Telegram.Bot`
- PostgreSQL
- Docker
- Polymarket APIs

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://docs.docker.com/get-docker/) with Docker Compose
- A Telegram account and bot token from [@BotFather](https://t.me/BotFather)


### Environment setup

1. Clone the repository:

   ```bash
   git clone https://github.com/filiperak/mercury.me.git
   cd mercury.me
   ```

2. Create a `.env` file in the repository root for Docker Compose:

   ```dotenv
   POSTGRES_PASSWORD=<YOUR_POSTGRES_PASSWORD>
   ```

   Use the same password in the application's PostgreSQL connection string. 

3. From the repository root, start PostgreSQL:

   ```bash
   docker compose up -d
   ```

   The database is exposed locally at `127.0.0.1:5432`.

4. Configure local application secrets from the `Mercury/` directory:

   ```bash
   cd Mercury
   dotnet user-secrets set "ConnectionStrings:Mercury" "Host=localhost;Port=5432;Database=mercury;Username=mercury;Password=<YOUR_POSTGRES_PASSWORD>"
   dotnet user-secrets set "TelegramBot:Token" "<YOUR_BOT_TOKEN>"
   ```


### Install and run

1. Restore dependencies:

   ```bash
   cd Mercury
   dotnet restore
   ```

2. Start the application:

   ```bash
   dotnet run
   ```

3. Open the bot in Telegram and send `/start`.

### Bot commands

| Command | Description |
| --- | --- |
| `/start` | Displays the welcome message and alert creation button |
| `/alert` | Starts creating a price alert |
| `/cancel` | Cancels the alert currently being created |

## BotFather Setup

Each contributor should use a separate bot token. 

### 1. Create the bot

1. Open Telegram and message [@BotFather](https://t.me/BotFather).
2. Send `/newbot`.
3. Enter a display name for the bot.
4. Enter a username (for example, `mercury_alerts_bot`).
5. BotFather will reply with an HTTP API token.

Treat the token as a secret.  Use it as `<YOUR_BOT_TOKEN>` in the user-secrets command or env config.

### 2. Configure bot commands

Send `/setcommands` to @BotFather, choose your bot, then send:

```text
start - Show the welcome message
alert - Create a price alert
cancel - Cancel the alert you're creating
```

### 3. Retrieve or rotate the token

To retrieve or rotate credentials later:

1. Send `/mybots` to @BotFather.
2. Choose your bot.
3. Open **API Token** to retrieve the current token, or use the BotFather options to revoke/regenerate it.

After rotating the token, update `TelegramBot:Token` in user secrets:

```bash
cd Mercury
dotnet user-secrets set "TelegramBot:Token" "<YOUR_BOT_TOKEN>"
```
