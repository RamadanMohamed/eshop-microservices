# Publishes every service on this machine into artifacts/publish/<service>, for
# docker-compose.local.yml. Use it when `docker compose build` can't restore NuGet
# packages inside containers (e.g. a corporate proxy that inspects HTTPS).
#
#   ./deploy/publish-local.ps1
#   docker compose -f docker-compose.yml -f docker-compose.local.yml up -d --build

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

$services = [ordered]@{
    'catalog'      = 'Services/Catalog/Catalog.Api/Catalog.Api.csproj'
    'basket'       = 'Services/Basket/Basket.Api/Basket.Api.csproj'
    'discount'     = 'Services/Discount/Discount.Grpc/Discount.Grpc.csproj'
    'ordering'     = 'Services/Ordering/Ordering.Api/Ordering.Api.csproj'
    'inventory'    = 'Services/Inventory/Inventory.Api/Inventory.Api.csproj'
    'loyalty'      = 'Services/Loyalty/Loyalty.Api/Loyalty.Api.csproj'
    'customer'     = 'Services/Customer/Customer.Api/Customer.Api.csproj'
    'review'       = 'Services/Review/Review.Api/Review.Api.csproj'
    'shipping'     = 'Services/Shipping/Shipping.Api/Shipping.Api.csproj'
    'notification' = 'Services/Notification/Notification.Api/Notification.Api.csproj'
    'identity'     = 'Services/Identity/Identity.Api/Identity.Api.csproj'
    'gateway'      = 'ApiGateways/YarpApiGateway/YarpApiGateway.csproj'
    'web'          = 'WebApps/Shopping.Web/Shopping.Web.csproj'
}

foreach ($name in $services.Keys) {
    $output = Join-Path $root "artifacts/publish/$name"
    if (Test-Path $output) { Remove-Item -Recurse -Force $output }
    Write-Host "Publishing $name..."
    dotnet publish (Join-Path $root $services[$name]) -c Release -o $output /p:UseAppHost=false --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw "Publishing $name failed" }
}
Write-Host "Done: artifacts/publish"
