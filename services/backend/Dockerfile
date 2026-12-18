# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Outback.Api/Outback.Api.csproj src/Outback.Api/
RUN dotnet restore src/Outback.Api/Outback.Api.csproj
COPY src/ src/
RUN dotnet publish src/Outback.Api/Outback.Api.csproj -c Release -o /app --no-restore

# Run: the host sets PORT, Program.cs listens on it
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    PORT=8080
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Outback.Api.dll"]
