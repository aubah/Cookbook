# Build: docker compose up --build   (see README "Run in Docker")
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Cookbook.Core/Cookbook.Core.csproj src/Cookbook.Core/
COPY src/Cookbook.Infrastructure/Cookbook.Infrastructure.csproj src/Cookbook.Infrastructure/
COPY src/Cookbook.Web/Cookbook.Web.csproj src/Cookbook.Web/
RUN dotnet restore src/Cookbook.Web/Cookbook.Web.csproj
COPY src/ src/
RUN dotnet publish src/Cookbook.Web/Cookbook.Web.csproj -c Release --no-restore -p:UseAppHost=false -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# data/ holds the SQLite DB; DataProtection-Keys keeps antiforgery tokens valid across restarts. Both are volumes.
RUN mkdir -p /app/data /home/app/.aspnet/DataProtection-Keys \
    && chown -R "$APP_UID" /app/data /home/app/.aspnet
COPY --from=build /out .
USER $APP_UID
# Inside the container listen on all interfaces; compose publishes the port on 127.0.0.1 only.
ENV Urls=http://+:5180 \
    ASPNETCORE_HTTP_PORTS=
EXPOSE 5180
ENTRYPOINT ["dotnet", "Cookbook.Web.dll"]
