FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /workspace
COPY global.json ./
COPY src/ ./src/
RUN dotnet publish src/AgendaBarbearia.Web/AgendaBarbearia.Web.csproj \
    --configuration Release --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "AgendaBarbearia.Web.dll"]
