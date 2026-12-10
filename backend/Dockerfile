FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/DynamicForecastHub.Domain/DynamicForecastHub.Domain.csproj src/DynamicForecastHub.Domain/
COPY src/DynamicForecastHub.Application/DynamicForecastHub.Application.csproj src/DynamicForecastHub.Application/
COPY src/DynamicForecastHub.Infrastructure/DynamicForecastHub.Infrastructure.csproj src/DynamicForecastHub.Infrastructure/
COPY src/DynamicForecastHub.Api/DynamicForecastHub.Api.csproj src/DynamicForecastHub.Api/
RUN dotnet restore src/DynamicForecastHub.Api/DynamicForecastHub.Api.csproj

COPY src/ src/
RUN dotnet publish src/DynamicForecastHub.Api/DynamicForecastHub.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 5289
ENTRYPOINT ["dotnet", "DynamicForecastHub.Api.dll"]
