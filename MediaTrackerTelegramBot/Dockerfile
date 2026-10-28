FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["MediaTrackerTelegramBot/MediaTrackerTelegramBot.csproj", "MediaTrackerTelegramBot/"]
RUN dotnet restore "MediaTrackerTelegramBot/MediaTrackerTelegramBot.csproj"
COPY . .
WORKDIR "/src/MediaTrackerTelegramBot"
RUN dotnet build "./MediaTrackerTelegramBot.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
# What /system reports as the version: build_and_push.sh passes the release, start_bot.sh and it the commit.
ARG RELEASE=dev
ARG COMMIT=unknown
RUN dotnet publish "./MediaTrackerTelegramBot.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false \
    /p:InformationalVersion=$RELEASE /p:SourceRevisionId=$COMMIT

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "MediaTrackerTelegramBot.dll"]
