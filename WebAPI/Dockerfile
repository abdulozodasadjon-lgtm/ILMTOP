FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore WebAPI/WebAPI.csproj
RUN dotnet publish WebAPI/WebAPI.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
# Папки для фото и логов принадлежат непривилегированному пользователю, от которого работает API.
RUN mkdir -p /app/uploads /app/logs && chown app:app /app/uploads /app/logs
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "WebAPI.dll"]
