FROM node:22-bookworm-slim AS ui
WORKDIR /web
COPY src/web/package*.json ./
RUN npm install --no-audit --no-fund
COPY src/web/ ./
RUN npm run build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Bank.Api/Bank.Api.csproj ./Bank.Api/
RUN dotnet restore Bank.Api/Bank.Api.csproj
COPY src/Bank.Api/ ./Bank.Api/
RUN dotnet publish Bank.Api/Bank.Api.csproj -c Release -o /out --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ ./
COPY --from=ui /web/dist/ ./wwwroot/
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet","Bank.Api.dll"]
