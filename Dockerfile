FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["ReadingTracker.Api/ReadingTracker.Api.csproj", "ReadingTracker.Api/"]
RUN dotnet restore "ReadingTracker.Api/ReadingTracker.Api.csproj"

COPY . .
WORKDIR "/src/ReadingTracker.Api"
RUN dotnet publish "ReadingTracker.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENV ASPNETCORE_ENVIRONMENT=Production
ENV Jwt__SecretKey="ChaveSecretaSuperSeguraComMaisDe32Caracteres_2026!"
ENV Jwt__Issuer="ReadingTracker.Api"
ENV Jwt__Audience="ReadingTracker.Client"
ENV Jwt__ExpirationHours="8"
ENV ConnectionStrings__DefaultConnection="Data Source=/tmp/readingtracker.db"

ENTRYPOINT ["dotnet", "ReadingTracker.Api.dll"]