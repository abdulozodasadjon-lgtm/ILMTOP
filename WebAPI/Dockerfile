# Фронтенд (React + Vite) собирается отдельно и кладётся в WebAPI/wwwroot.
FROM node:22-alpine AS frontend
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
COPY --from=frontend /src/WebAPI/wwwroot ./WebAPI/wwwroot
RUN dotnet restore WebAPI/WebAPI.csproj
RUN dotnet publish WebAPI/WebAPI.csproj --configuration Release --output /app/publish --no-restore -p:SkipFrontendBuild=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
# Папки для фото и логов принадлежат непривилегированному пользователю, от которого работает API.
RUN mkdir -p /app/uploads /app/logs && chown app:app /app/uploads /app/logs
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "WebAPI.dll"]
