# 1. Database
cp .env.example .env        # then set your own password  
docker compose up -d

# 2. App secrets (run in Mercury/)
cd Mercury  
dotnet user-secrets set "ConnectionStrings:Mercury" "Host=localhost;Port=5432;Database=mercury;Username=mercury;Password=<same as .env>"  
dotnet user-secrets set "TelegramBot:Token" "<token from @BotFather>"

# 3. Run
dotnet run