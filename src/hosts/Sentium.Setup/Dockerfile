# syntax=docker/dockerfile:1
# The setup wizard's UI: a second Vite entry of the portal package, built into Sentium.Setup's wwwroot.
FROM node:22-alpine AS ui
RUN npm install -g pnpm@12.9.1
WORKDIR /src
COPY package.json pnpm-workspace.yaml pnpm-lock.yaml ./
COPY src/clients/sentium-portal/package.json src/clients/sentium-portal/
COPY e2e/package.json e2e/
RUN pnpm install --frozen-lockfile --filter sentium-portal
COPY src/clients/sentium-portal/ src/clients/sentium-portal/
RUN pnpm --filter sentium-portal build:setup

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
COPY --from=ui /src/src/hosts/Sentium.Setup/wwwroot src/hosts/Sentium.Setup/wwwroot
RUN --mount=type=cache,target=/root/.nuget/packages,sharing=locked \
    dotnet publish src/hosts/Sentium.Setup/Sentium.Setup.csproj \
    -c Release -o /app /p:UseAppHost=false /p:TreatWarningsAsErrors=false /p:RestoreLockedMode=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_NOLOGO=1
EXPOSE 8080

# Compose runs it as the installing user (SETUP_USER) with a read-only root file system; it writes only to /install.
ENTRYPOINT ["dotnet", "/app/Sentium.Setup.dll"]
