FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["ServiceA/ServiceA.csproj", "ServiceA/"]
COPY ["ServiceB/Protos/inventory.proto", "ServiceB/Protos/"]

RUN dotnet restore "ServiceA/ServiceA.csproj"

COPY . .
WORKDIR /src/ServiceA

RUN dotnet publish "ServiceA.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ServiceA.dll"]
