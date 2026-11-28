# syntax=docker/dockerfile:1
# ObiKargo API imajı. Build bağlamı: ./api  (docker build -t obikargo-api ./api)

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Katman önbelleği için önce yalnızca restore'u etkileyen dosyalar kopyalanır.
# Sonu "*" ile biten dosyalar isteğe bağlıdır (yoksa atlanır).
COPY ObiKargo.slnx Directory.Build.props* Directory.Packages.props* global.json* nuget.config* ./
COPY src/ObiKargo.Api/ObiKargo.Api.csproj src/ObiKargo.Api/
RUN dotnet restore src/ObiKargo.Api/ObiKargo.Api.csproj

# Kaynak kodun tamamı (testler imaja girmez).
COPY src/ src/
# --no-restore bilinçli olarak yok: ileride src/ altına başka bir proje eklenirse
# publish eksik restore'u kendisi tamamlar, build kırılmaz.
RUN dotnet publish src/ObiKargo.Api/ObiKargo.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# Resmî imajla gelen root olmayan "app" kullanıcısı (UID 1654). /app salt okunurdur.
USER $APP_UID

ENTRYPOINT ["dotnet", "ObiKargo.Api.dll"]
