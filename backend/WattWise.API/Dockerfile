FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/Directory.Build.props backend/
COPY backend/WattWise.Domain/*.csproj backend/WattWise.Domain/
COPY backend/WattWise.Application/*.csproj backend/WattWise.Application/
COPY backend/WattWise.Infrastructure/*.csproj backend/WattWise.Infrastructure/
COPY backend/WattWise.API/*.csproj backend/WattWise.API/
RUN dotnet restore backend/WattWise.API/WattWise.API.csproj
COPY backend/ backend/
RUN dotnet publish backend/WattWise.API/WattWise.API.csproj -c Release -o /out --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /out .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh","-c","dotnet WattWise.API.dll --urls http://+:${PORT:-8080}"]
