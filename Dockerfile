FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY UtilityBilling.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/data
ENV ASPNETCORE_URLS=http://+:8000
ENV DATABASE_URL="Data Source=/app/data/utility_billing.db"
EXPOSE 8000
ENTRYPOINT ["dotnet", "UtilityBilling.dll"]
