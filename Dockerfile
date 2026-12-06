# Imagen de EnvíaYa en dos etapas: se compila con el SDK y se ejecuta solo con el runtime de ASP.NET.
#   docker build -t enviaya .
# Para levantarla junto con SQL Server, ver docker-compose.yml.

# ---- Compilación ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /src

# Primero solo los .csproj: mientras no cambien las dependencias, Docker reutiliza la capa del restore.
COPY global.json ./
COPY src/EnviaYa.Core/EnviaYa.Core.csproj src/EnviaYa.Core/
COPY src/EnviaYa.Infrastructure/EnviaYa.Infrastructure.csproj src/EnviaYa.Infrastructure/
COPY src/EnviaYa.Web/EnviaYa.Web.csproj src/EnviaYa.Web/
RUN dotnet restore src/EnviaYa.Web/EnviaYa.Web.csproj

COPY src/ src/
RUN dotnet publish src/EnviaYa.Web/EnviaYa.Web.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- Ejecución ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

# QuestPDF dibuja con Skia, que en Linux necesita fontconfig para generar la guía en PDF.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=compilar /app .

# App_Data guarda los correos en modo "Carpeta": es lo único donde la app necesita escribir.
RUN mkdir -p /app/App_Data && chown "$APP_UID" /app/App_Data

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Usuario sin privilegios que ya trae la imagen oficial (no root).
USER $APP_UID
ENTRYPOINT ["dotnet", "EnviaYa.Web.dll"]
