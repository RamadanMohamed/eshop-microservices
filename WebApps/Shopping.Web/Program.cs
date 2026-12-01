using BuildingBlocks.Observability;
using Shopping.Web.Services.Auth;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability("shopping-web");

builder.Services.AddControllersWithViews(options =>
    // Every form post must carry the anti-forgery token
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddShopAuthentication(builder.Configuration);

// All API calls go through the gateway, carry the user's access token,
// and get retries / timeouts / circuit breaking from the standard resilience handler
var gateway = new Uri(builder.Configuration["ApiSettings:GatewayAddress"]!);
void AddGatewayClient<T>() where T : class =>
    builder.Services.AddRefitClient<T>()
        .ConfigureHttpClient(c => c.BaseAddress = gateway)
        .AddHttpMessageHandler<AccessTokenHandler>()
        .AddStandardResilienceHandler();

AddGatewayClient<ICatalogService>();
AddGatewayClient<IBasketService>();
AddGatewayClient<IOrderingService>();
AddGatewayClient<ILoyaltyService>();
AddGatewayClient<IInventoryService>();
AddGatewayClient<ICustomerService>();
AddGatewayClient<IReviewService>();
AddGatewayClient<IShippingService>();
AddGatewayClient<IAdminService>();
AddGatewayClient<IIdentityService>();

// Department/category menu shown on every page (cached)
builder.Services.AddMemoryCache();
builder.Services.AddScoped<ICategoryMenu, CategoryMenu>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseObservability();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
