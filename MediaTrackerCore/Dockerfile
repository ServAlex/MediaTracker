FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
# curl is for the Compose healthcheck on /health; the base image has no HTTP client.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["MediaTrackerCore/MediaTrackerCore.csproj", "MediaTrackerCore/"]
RUN dotnet restore "MediaTrackerCore/MediaTrackerCore.csproj"
COPY . .
WORKDIR "/src/MediaTrackerCore"
RUN dotnet build "./MediaTrackerCore.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./MediaTrackerCore.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "MediaTrackerCore.dll"]
