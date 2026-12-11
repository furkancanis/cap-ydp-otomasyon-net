# ÇAP / YDP Öğrenci Takip Otomasyonu — .NET 8 üretim imajı
# Derleme:   docker build -t cap-ydp-otomasyon .
# Çalıştırma (uygulama + PostgreSQL birlikte): docker compose up -d --build  ->  http://localhost:8080

# 1) Derleme aşaması: SDK imajında yayın çıktısı üretilir
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY CapYdp.csproj ./
RUN dotnet restore CapYdp.csproj
COPY . ./
RUN dotnet publish CapYdp.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# 2) Çalışma aşaması: yalnızca ASP.NET çalışma zamanı (SDK ve kaynak kod imaja girmez)
FROM mcr.microsoft.com/dotnet/aspnet:8.0
LABEL org.opencontainers.image.title="ÇAP / YDP Öğrenci Takip Otomasyonu" \
      org.opencontainers.image.description="Selçuk Üniversitesi Bilgisayar Mühendisliği ÇAP/YDP öğrenci takip sistemi (ASP.NET Core 8 + PostgreSQL)" \
      org.opencontainers.image.source="https://github.com/furkancanis/cap-ydp-otomasyon-net" \
      org.opencontainers.image.authors="Furkan Caniş"
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_ENVIRONMENT=Production \
    TRUST_PROXY=1 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
# Uygulama root olmayan "app" kullanıcısıyla çalışır (.NET 8 imajında hazır)
USER app
EXPOSE 8080
# Sağlık kontrolü: /saglik uç noktası (imajda curl yok; bash ile HTTP isteği)
HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=5 \
  CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/${PORT:-8080} && printf "GET /saglik HTTP/1.0\r\nHost: localhost\r\n\r\n" >&3 && grep -q "\"durum\":\"ok\"" <&3' || exit 1
# Render/Railway PORT değişkenini verir; yoksa 8080
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet CapYdp.dll"]
