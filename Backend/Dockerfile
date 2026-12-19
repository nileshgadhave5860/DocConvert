FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet restore api/api.csproj
RUN dotnet publish api/api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        libreoffice \
        qpdf \
        tesseract-ocr \
        tesseract-ocr-eng \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

RUN mkdir -p /app/storage \
    && chown -R $APP_UID:$APP_UID /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    Tesseract__DataPath=/usr/share/tesseract-ocr/5/tessdata

EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "api.dll"]
