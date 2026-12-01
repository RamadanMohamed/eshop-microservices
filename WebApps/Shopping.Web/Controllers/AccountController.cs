using Shopping.Web.Models.Account;
using Shopping.Web.Models.Customer;

namespace Shopping.Web.Controllers;

public class AccountController(IIdentityService identity, ShopSignInManager signIn, ICustomerService customers,
                               ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirect(SafeReturn(returnUrl));
        return View(new LoginModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginModel model)
    {
        if (!ModelState.IsValid)
            return View(model);
        try
        {
            var tokens = await identity.Login(new LoginApiRequest(model.UserNameOrEmail, model.Password));
            await signIn.SignIn(tokens, model.RememberMe);
            return LocalRedirect(SafeReturn(model.ReturnUrl));
        }
        catch (ApiException ex)
        {
            ModelState.AddModelError(string.Empty, ApiErrors.Message(ex));
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null) => View(new RegisterModel { ReturnUrl = returnUrl });

    [HttpPost]
    public async Task<IActionResult> Register(RegisterModel model)
    {
        if (!ModelState.IsValid)
            return View(model);
        try
        {
            var tokens = await identity.Register(new RegisterApiRequest(model.UserName, model.Email, model.Password, model.FirstName, model.LastName));
            await signIn.SignIn(tokens, rememberMe: false);
            TempData["AccountMessage"] = $"Welcome, {model.FirstName}! Your account is ready.";
            return LocalRedirect(SafeReturn(model.ReturnUrl));
        }
        catch (ApiException ex)
        {
            ModelState.AddModelError(string.Empty, ApiErrors.Message(ex));
            return View(model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOut();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();

    [Authorize]
    public async Task<IActionResult> Profile()
    {
        var profile = await customers.GetMyProfile();
        return View(profile);
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Profile(UpdateProfileModel model)
    {
        if (!ModelState.IsValid)
            return View(await customers.GetMyProfile());
        try
        {
            await customers.UpdateMyProfile(model);
            TempData["AccountMessage"] = "Your details were saved.";
        }
        catch (ApiException ex)
        {
            TempData["AccountError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["AccountError"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Profile));
        }
        try
        {
            var tokens = await identity.ChangePassword(new ChangePasswordApiRequest(model.CurrentPassword, model.NewPassword));
            await signIn.SignIn(tokens, rememberMe: false); // other sessions were signed out
            TempData["AccountMessage"] = "Your password was changed.";
        }
        catch (ApiException ex)
        {
            TempData["AccountError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> SaveAddress(Guid? addressId, CustomerAddressModel address)
    {
        try
        {
            if (addressId is null) await customers.AddAddress(address);
            else await customers.UpdateAddress(addressId.Value, address);
            TempData["AccountMessage"] = "Address saved.";
        }
        catch (ApiException ex)
        {
            TempData["AccountError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> DeleteAddress(Guid addressId)
    {
        try
        {
            await customers.DeleteAddress(addressId);
        }
        catch (ApiException ex)
        {
            logger.LogWarning(ex, "Delete address failed");
            TempData["AccountError"] = ApiErrors.Message(ex);
        }
        return RedirectToAction(nameof(Profile));
    }

    private string SafeReturn(string? returnUrl) => Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
}
