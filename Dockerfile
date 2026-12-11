# syntax=docker/dockerfile:1
# 1. Build the Angular app into the API's wwwroot
FROM node:22-alpine AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npx ng build

# 2. Publish the ASP.NET Core API (with the Angular files)
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS api
WORKDIR /src/api
COPY api/Helpdesk.Api/Helpdesk.Api.csproj Helpdesk.Api/
RUN dotnet restore Helpdesk.Api/Helpdesk.Api.csproj -r linux-musl-x64
COPY api/Helpdesk.Api/ Helpdesk.Api/
COPY --from=web /src/api/Helpdesk.Api/wwwroot Helpdesk.Api/wwwroot
RUN dotnet publish Helpdesk.Api/Helpdesk.Api.csproj -c Release -r linux-musl-x64 --self-contained false --no-restore -o /out

# 3. Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 DataDir=/data DOTNET_gcServer=0
RUN mkdir /data && chown $APP_UID /data
COPY --from=api /out ./
USER $APP_UID
EXPOSE 8080
VOLUME /data
HEALTHCHECK --interval=30s --timeout=5s --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/api/health || exit 1
ENTRYPOINT ["dotnet", "Helpdesk.Api.dll"]
