FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig GarageLogiq.slnx ./
COPY src/GarageLogiq.Domain/GarageLogiq.Domain.csproj src/GarageLogiq.Domain/
COPY src/GarageLogiq.Application/GarageLogiq.Application.csproj src/GarageLogiq.Application/
COPY src/GarageLogiq.Infrastructure/GarageLogiq.Infrastructure.csproj src/GarageLogiq.Infrastructure/
COPY src/GarageLogiq.Api/GarageLogiq.Api.csproj src/GarageLogiq.Api/

RUN dotnet restore src/GarageLogiq.Api/GarageLogiq.Api.csproj

COPY src/ src/
RUN dotnet publish src/GarageLogiq.Api/GarageLogiq.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN mkdir -p /app/storage/attachments && chown -R $APP_UID:$APP_UID /app/storage
USER $APP_UID

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "GarageLogiq.Api.dll"]
