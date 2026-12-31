FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /repo
COPY Directory.Build.props ./
COPY src/Api/AgenticFaultAssistant.Api.csproj src/Api/
RUN dotnet restore src/Api
COPY src/Api src/Api
RUN dotnet publish src/Api -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
RUN mkdir /data && chown app:app /data
USER app
ENV ConnectionStrings__Incidents="Data Source=/data/incidents.db"
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgenticFaultAssistant.Api.dll"]
