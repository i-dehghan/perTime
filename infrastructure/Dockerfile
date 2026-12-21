# syntax=docker/dockerfile:1
FROM node:24.22.3-bookworm-slim AS web-build
WORKDIR /src
COPY apps/web/package.json apps/web/package-lock.json apps/web/
RUN cd apps/web && npm ci --no-audit --no-fund
COPY apps/web/ apps/web/
COPY design/tokens/ design/tokens/
RUN cd apps/web && npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.100 AS api-build
WORKDIR /src
COPY global.json VERSION ./
COPY apps/backend/ apps/backend/
RUN dotnet restore apps/backend/src/Hosts/PerTime.Api/PerTime.Api.csproj --locked-mode -p:IncludeLocalWorkspace=false
RUN dotnet publish apps/backend/src/Hosts/PerTime.Api/PerTime.Api.csproj -c Release --no-restore -o /out -p:IncludeLocalWorkspace=false /p:UseAppHost=false -p:Version="$(cat VERSION)"

FROM mcr.microsoft.com/dotnet/aspnet:10.0.3 AS release
WORKDIR /app
COPY --from=api-build /out/ ./
COPY --from=web-build /src/apps/web/dist/admin/browser/ ./web/
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=https://+:8443 \
    Web__Root=/app/web \
    Workspace__Enabled=false \
    Demo__Enabled=false \
    Kavenegar__OtpEnabled=false \
    Kavenegar__ReminderEnabled=false \
    Kavenegar__ReconciliationEnabled=false \
    Payments__SandboxEnabled=false
EXPOSE 8443
USER app
ENTRYPOINT ["dotnet","PerTime.Api.dll"]
