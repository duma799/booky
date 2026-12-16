FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Booky.Api.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build --chown=app:app /app ./
RUN mkdir logs && chown app:app logs
USER $APP_UID
ENTRYPOINT ["dotnet", "Booky.Api.dll"]
