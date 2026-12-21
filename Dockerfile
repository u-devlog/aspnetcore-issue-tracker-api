FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Starter.Api/Starter.Api.csproj ./
RUN dotnet restore Starter.Api.csproj
COPY src/Starter.Api/ ./
RUN dotnet publish Starter.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER root
RUN mkdir -p /attachments && chown $APP_UID /attachments
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Starter.Api.dll"]
