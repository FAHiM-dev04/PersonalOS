FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/PersonalOS.Domain/ src/PersonalOS.Domain/
COPY src/PersonalOS.Application/ src/PersonalOS.Application/
COPY src/PersonalOS.SyncServer/ src/PersonalOS.SyncServer/
RUN dotnet restore src/PersonalOS.SyncServer/PersonalOS.SyncServer.csproj
RUN dotnet publish src/PersonalOS.SyncServer/PersonalOS.SyncServer.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5080
EXPOSE 5080
ENTRYPOINT ["dotnet", "PersonalOS.SyncServer.dll"]
