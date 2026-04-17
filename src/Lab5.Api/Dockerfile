FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Lab5.Api/Lab5.Api.csproj", "Lab5.Api/"]
COPY ["Lab5.Data/Lab5.Data.csproj", "Lab5.Data/"]
RUN dotnet restore "Lab5.Api/Lab5.Api.csproj"
COPY . .
WORKDIR "/src/Lab5.Api"
RUN dotnet build "Lab5.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Lab5.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Lab5.Api.dll"]
