# Контекст сборки — backend/. В локальном Compose nugetcache заменяется
# дополнительным контекстом с кэшем пакетов разработчика.
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:9.0
FROM scratch AS nugetcache

FROM ${SDK_IMAGE} AS build
WORKDIR /src
ENV NUGET_FALLBACK_PACKAGES=/nuget-fallback
COPY building-blocks/BuildingBlocks/Sellevate.BuildingBlocks.csproj building-blocks/BuildingBlocks/
COPY modules/Ai/Sellevate.Ai.csproj modules/Ai/
COPY modules/Analytics/Sellevate.Analytics.csproj modules/Analytics/
COPY modules/Company/Sellevate.Company.csproj modules/Company/
COPY modules/Gamification/Sellevate.Gamification.csproj modules/Gamification/
COPY modules/Identity/Sellevate.Identity.csproj modules/Identity/
COPY modules/Learning/Sellevate.Learning.csproj modules/Learning/
COPY modules/Notification/Sellevate.Notification.csproj modules/Notification/
COPY modules/Organization/Sellevate.Organization.csproj modules/Organization/
COPY modules/Social/Sellevate.Social.csproj modules/Social/
COPY host/Sellevate.Api/Sellevate.Api.csproj host/Sellevate.Api/
RUN --mount=type=bind,from=nugetcache,target=/nuget-fallback,ro \
    dotnet restore host/Sellevate.Api/Sellevate.Api.csproj
COPY building-blocks/ building-blocks/
COPY modules/ modules/
COPY host/Sellevate.Api/ host/Sellevate.Api/
RUN --mount=type=bind,from=nugetcache,target=/nuget-fallback,ro \
    dotnet publish host/Sellevate.Api/Sellevate.Api.csproj -c Release --no-restore \
        -o /app/publish /p:UseAppHost=false && \
    test -s /app/publish/SeedAssets/avatar-00.png && \
    chmod 0444 /app/publish/appsettings.json

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Sellevate.Api.dll"]
