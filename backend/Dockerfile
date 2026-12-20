FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/RestaurantOS.Domain/RestaurantOS.Domain.csproj src/RestaurantOS.Domain/
COPY src/RestaurantOS.Application/RestaurantOS.Application.csproj src/RestaurantOS.Application/
COPY src/RestaurantOS.Infrastructure/RestaurantOS.Infrastructure.csproj src/RestaurantOS.Infrastructure/
COPY src/RestaurantOS.API/RestaurantOS.API.csproj src/RestaurantOS.API/
RUN dotnet restore src/RestaurantOS.API/RestaurantOS.API.csproj

COPY src/ src/
RUN dotnet publish src/RestaurantOS.API/RestaurantOS.API.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# RestaurantClock and the nightly demo reset need Europe/Berlin. Fail the build if the base image drops tzdata.
RUN test -f /usr/share/zoneinfo/Europe/Berlin

WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

USER $APP_UID
ENTRYPOINT ["dotnet", "RestaurantOS.API.dll"]
