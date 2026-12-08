# 1. Build Stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY ["AirbnbClone.Api/AirbnbClone.Api.csproj", "AirbnbClone.Api/"]
RUN dotnet restore "AirbnbClone.Api/AirbnbClone.Api.csproj"

# Copy source and build in Release mode
COPY . .
WORKDIR "/src/AirbnbClone.Api"
RUN dotnet build "AirbnbClone.Api.csproj" -c Release -o /app/build

# 2. Publish Stage
FROM build AS publish
RUN dotnet publish "AirbnbClone.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# 3. Final Production Runtime Stage (Google Cloud Run)
FROM mcr.microsoft.com/dotnet/aspnet:8.0-alpine AS final
WORKDIR /app

# Install icu-libs for globalization & curl for optional container healthcheck
RUN apk add --no-cache curl icu-libs

# Configure Kestrel for Cloud Run (0.0.0.0:8080 default, overridden dynamically if PORT is set)
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://0.0.0.0:8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

# Copy published artifacts
COPY --from=publish /app/publish .

EXPOSE 8080

ENTRYPOINT ["dotnet", "AirbnbClone.Api.dll"]


