# 1. Build Stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY ["AirbnbClone.Api/AirbnbClone.Api.csproj", "AirbnbClone.Api/"]
RUN dotnet restore "AirbnbClone.Api/AirbnbClone.Api.csproj"

# Copy full source and build
COPY . .
WORKDIR "/src/AirbnbClone.Api"
RUN dotnet build "AirbnbClone.Api.csproj" -c Release -o /app/build

# 2. Publish Stage
FROM build AS publish
RUN dotnet publish "AirbnbClone.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# 3. Final Production Runtime Stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS final
WORKDIR /app

# Install curl for container healthcheck
RUN apk add --no-cache curl icu-libs

# Set environment variables for production
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

# Copy published artifacts
COPY --from=publish /app/publish .

# Healthcheck
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:8080/health || exit 1

EXPOSE 8080

ENTRYPOINT ["dotnet", "AirbnbClone.Api.dll"]
