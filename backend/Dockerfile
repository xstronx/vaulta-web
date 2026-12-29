# ---- Compilación ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo el .csproj, para aprovechar la caché de capas en el restore
COPY src/AhorroPersonal.Api/AhorroPersonal.Api.csproj src/AhorroPersonal.Api/
RUN dotnet restore src/AhorroPersonal.Api/AhorroPersonal.Api.csproj

COPY src/ src/
RUN dotnet publish src/AhorroPersonal.Api/AhorroPersonal.Api.csproj -c Release -o /app/publish --no-restore

# ---- Ejecución ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AhorroPersonal.Api.dll"]
