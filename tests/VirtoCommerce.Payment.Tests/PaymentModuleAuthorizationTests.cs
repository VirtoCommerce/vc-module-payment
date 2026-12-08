using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json;
using VirtoCommerce.PaymentModule.Core;
using VirtoCommerce.PaymentModule.Core.Exceptions;
using VirtoCommerce.PaymentModule.Core.Model;
using VirtoCommerce.PaymentModule.Core.Model.Search;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data;
using VirtoCommerce.PaymentModule.Data.Authorization;
using VirtoCommerce.PaymentModule.Data.MCP.StoreSetup;
using VirtoCommerce.PaymentModule.Web.Controllers.Api;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.JsonConverters;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.StoreModule.Core.MCP.StoreSetup;
using VirtoCommerce.StoreModule.Core.Security;
using Xunit;

namespace VirtoCommerce.Payment.Tests;

public class PaymentModuleAuthorizationTests
{
    private const string Read = ModuleConstants.Security.Permissions.Read;
    private const string Update = ModuleConstants.Security.Permissions.Update;
    private const string StoreA = "StoreA";
    private const string StoreB = "StoreB";

    private static readonly JsonSerializerSettings _jsonSettings = CreateJsonSettings();

    // ---------- Permission registration ----------

    [Fact]
    public void Module_Defines_Payment_Permissions()
    {
        Assert.Equal(["payment:read", "payment:update"], ModuleConstants.Security.Permissions.AllPermissions);
    }

    [Fact]
    public void Controller_Requires_Authenticated_User_And_Allows_No_Anonymous_Action()
    {
        Assert.NotNull(typeof(PaymentModuleController).GetCustomAttribute<AuthorizeAttribute>());

        var actions = typeof(PaymentModuleController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.NotEmpty(actions);
        Assert.All(actions, action => Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>()));
    }

    [Fact]
    public void GetRegisteredPaymentMethods_Requires_Read_Permission()
    {
        var policies = typeof(PaymentModuleController)
            .GetMethod(nameof(PaymentModuleController.GetRegisteredPaymentMethods))!
            .GetCustomAttributes<AuthorizeAttribute>()
            .Select(x => x.Policy);

        Assert.Contains(Read, policies);
    }

    [Fact]
    public void StoreSetupPart_Is_Guarded_By_Payment_Permissions_Scoped_To_Stores()
    {
        var part = new PaymentStoreSetupPart(
            Mock.Of<IPaymentMethodsRegistrar>(),
            Mock.Of<IPaymentMethodsSearchService>(),
            Mock.Of<IPaymentMethodsService>(),
            Mock.Of<ISettingsRegistrar>(),
            Mock.Of<IStoreSetupSettings>(),
            Mock.Of<IStoreSetupFindings>());

        var permissions = part.Permissions;

        Assert.Equal(Read, permissions.Read);
        Assert.Equal(Update, permissions.Update);
        Assert.Equal(Update, permissions.Create);
        Assert.Equal(nameof(StoreSelectedScope), permissions.ScopeType);
    }

    // ---------- Authorization handler ----------

    [Fact]
    public async Task Handler_Administrator_Is_Authorized_For_Any_Store()
    {
        var user = CreateUser(new Claim(ClaimTypes.Role, PlatformConstants.Security.SystemRoles.Administrator));

        Assert.True(await AuthorizeAsync(user, Method("1", StoreB), Update));
    }

    [Fact]
    public async Task Handler_Global_Permission_Is_Authorized_For_Any_Store_And_No_Resource()
    {
        var user = CreateUser(GlobalPermission(Update));

        Assert.True(await AuthorizeAsync(user, Method("1", StoreB), Update));
        Assert.True(await AuthorizeAsync(user, null, Update));
    }

    [Fact]
    public async Task Handler_User_Without_Permission_Is_Not_Authorized()
    {
        var user = CreateUser(GlobalPermission("store:read"));

        Assert.False(await AuthorizeAsync(user, Method("1", StoreA), Update));
        Assert.False(await AuthorizeAsync(user, new PaymentMethodsSearchCriteria { StoreId = StoreA }, Read));
    }

    [Fact]
    public async Task Handler_Scoped_Permission_Is_Authorized_Only_For_Its_Store()
    {
        var user = CreateUser(ScopedPermission(Update, StoreA));

        Assert.True(await AuthorizeAsync(user, Method("1", StoreA), Update));
        Assert.True(await AuthorizeAsync(user, StoreA, Update));
        Assert.False(await AuthorizeAsync(user, Method("1", StoreB), Update));
        Assert.False(await AuthorizeAsync(user, Method("1", null), Update));
        Assert.False(await AuthorizeAsync(user, null, Update));
    }

    [Fact]
    public async Task Handler_Scoped_Search_Requires_An_Allowed_Store()
    {
        var user = CreateUser(ScopedPermission(Read, StoreA));

        Assert.True(await AuthorizeAsync(user, new PaymentMethodsSearchCriteria { StoreId = StoreA }, Read));
        Assert.False(await AuthorizeAsync(user, new PaymentMethodsSearchCriteria { StoreId = StoreB }, Read));
        Assert.False(await AuthorizeAsync(user, new PaymentMethodsSearchCriteria(), Read));
    }

    [Fact]
    public async Task Handler_Scoped_Read_Does_Not_Grant_Update()
    {
        var user = CreateUser(ScopedPermission(Read, StoreA));

        Assert.False(await AuthorizeAsync(user, Method("1", StoreA), Update));
    }

    [Fact]
    public async Task Handler_Combines_Scopes_From_Several_Roles()
    {
        var user = CreateUser(ScopedPermission(Update, StoreA), ScopedPermission(Update, StoreB));

        Assert.True(await AuthorizeAsync(user, Method("1", StoreA), Update));
        Assert.True(await AuthorizeAsync(user, Method("1", StoreB), Update));
        Assert.False(await AuthorizeAsync(user, Method("1", "StoreC"), Update));
    }

    // ---------- Controller ----------

    [Fact]
    public async Task UpdatePaymentMethod_User_Without_Permission_Cannot_Enable_Manual_Method()
    {
        // A user without payment permissions cannot create or change payment methods.
        var (controller, crudService) = CreateController(CreateUser(new Claim(ClaimTypes.Name, "customer")));
        var manualMethod = new DefaultManualPaymentMethod { StoreId = StoreA, IsActive = true };

        var result = await controller.UpdatePaymentMethod(manualMethod);

        Assert.IsType<ForbidResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Never);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Global_Permission_Saves()
    {
        var (controller, crudService) = CreateController(CreateUser(GlobalPermission(Update)));

        var result = await controller.UpdatePaymentMethod(Method("1", StoreB));

        Assert.IsType<OkObjectResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Once);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Scoped_User_Can_Update_Own_Store()
    {
        var (controller, crudService) = CreateController(CreateUser(ScopedPermission(Update, StoreA)), Method("1", StoreA));

        var result = await controller.UpdatePaymentMethod(Method("1", StoreA));

        Assert.IsType<OkObjectResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Once);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Scoped_User_Cannot_Update_Other_Store()
    {
        var (controller, crudService) = CreateController(CreateUser(ScopedPermission(Update, StoreA)));

        var result = await controller.UpdatePaymentMethod(Method("1", StoreB));

        Assert.IsType<ForbidResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Never);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Scoped_User_Cannot_Take_Over_Other_Store_Method_By_Changing_StoreId()
    {
        // Existing method "1" belongs to StoreB; the request claims StoreA, which the user manages.
        var (controller, crudService) = CreateController(CreateUser(ScopedPermission(Update, StoreA)), Method("1", StoreB));

        var result = await controller.UpdatePaymentMethod(Method("1", StoreA));

        Assert.IsType<ForbidResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Never);
    }

    [Fact]
    public async Task GetPaymentMethodById_Scoped_User_Cannot_Read_Other_Store_Method()
    {
        var (controller, _) = CreateController(CreateUser(ScopedPermission(Read, StoreA)), Method("1", StoreA), Method("2", StoreB));

        Assert.IsType<OkObjectResult>((await controller.GetPaymentMethodById("1")).Result);
        Assert.IsType<ForbidResult>((await controller.GetPaymentMethodById("2")).Result);
    }

    [Fact]
    public async Task GetPaymentMethodById_User_Without_Permission_Is_Forbidden()
    {
        var (controller, _) = CreateController(CreateUser(new Claim(ClaimTypes.Name, "customer")), Method("1", StoreA));

        Assert.IsType<ForbidResult>((await controller.GetPaymentMethodById("1")).Result);
    }

    [Fact]
    public async Task SearchPaymentMethods_Scoped_User_Can_Search_Only_Own_Store()
    {
        var (controller, _) = CreateController(CreateUser(ScopedPermission(Read, StoreA)));

        Assert.IsType<OkObjectResult>((await controller.SearchPaymentMethods(new PaymentMethodsSearchCriteria { StoreId = StoreA })).Result);
        Assert.IsType<ForbidResult>((await controller.SearchPaymentMethods(new PaymentMethodsSearchCriteria { StoreId = StoreB })).Result);
        Assert.IsType<ForbidResult>((await controller.SearchPaymentMethods(new PaymentMethodsSearchCriteria())).Result);
    }

    [Fact]
    public void Module_Registers_Payment_Store_Authorization_Handler()
    {
        var services = new ServiceCollection();

        new VirtoCommerce.PaymentModule.Web.Module().Initialize(services);

        Assert.Contains(services, x => x.ServiceType == typeof(IAuthorizationHandler) && x.ImplementationType == typeof(PaymentStoreAuthorizationHandler));
    }

    [Fact]
    public async Task Handler_Matches_Store_Id_Ignoring_Case()
    {
        var user = CreateUser(ScopedPermission(Update, StoreA));

        Assert.True(await AuthorizeAsync(user, Method("1", StoreA.ToLowerInvariant()), Update));
        Assert.True(await AuthorizeAsync(user, new PaymentMethodsSearchCriteria { StoreId = StoreA.ToUpperInvariant() }, Update));
    }

    [Fact]
    public async Task GetPaymentMethodById_Unknown_Id_Returns_Empty_Result_For_Global_And_403_For_Scoped_User()
    {
        var (globalController, _) = CreateController(CreateUser(GlobalPermission(Read)));
        var (scopedController, _) = CreateController(CreateUser(ScopedPermission(Read, StoreA)));

        var globalResult = Assert.IsType<OkObjectResult>((await globalController.GetPaymentMethodById("missing")).Result);
        Assert.Null(globalResult.Value);
        Assert.IsType<ForbidResult>((await scopedController.GetPaymentMethodById("missing")).Result);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Without_Body_Is_Bad_Request()
    {
        var (controller, crudService) = CreateController(CreateUser(GlobalPermission(Update)));

        var result = await controller.UpdatePaymentMethod(null);

        Assert.IsType<BadRequestResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Never);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Scoped_User_Can_Create_Method_For_Own_Store()
    {
        var (controller, crudService) = CreateController(CreateUser(ScopedPermission(Update, StoreA)));

        var result = await controller.UpdatePaymentMethod(Method(null, StoreA));

        Assert.IsType<OkObjectResult>(result.Result);
        crudService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()), Times.Once);
    }

    [Fact]
    public async Task UpdatePaymentMethod_Id_Conflicting_In_Letter_Case_Is_Bad_Request()
    {
        var (controller, crudService) = CreateController(CreateUser(GlobalPermission(Update)));
        crudService
            .Setup(x => x.SaveChangesAsync(It.IsAny<IList<PaymentMethod>>()))
            .ThrowsAsync(new PaymentMethodIdConflictException("conflict"));

        var result = await controller.UpdatePaymentMethod(Method("B-GUID", StoreA));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal("conflict", badRequest.Value);
    }

    // ---------- Helpers ----------

    private static PaymentMethod Method(string id, string storeId)
    {
        return new TestPaymentMethod("TestMethod") { Id = id, StoreId = storeId };
    }

    private static ClaimsPrincipal CreateUser(params Claim[] claims)
    {
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static Claim GlobalPermission(string permission)
    {
        return new Claim(PlatformConstants.Security.Claims.PermissionClaimType, permission);
    }

    private static Claim ScopedPermission(string permission, string storeId)
    {
        var result = new Permission { Name = permission };
        result.AssignedScopes.Add(new StoreSelectedScope { Scope = storeId });
        return result.ToClaim(_jsonSettings);
    }

    private static IAuthorizationService CreateAuthorizationService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddOptions<MvcNewtonsoftJsonOptions>()
            .Configure(options => options.SerializerSettings.Converters.Add(new PolymorphJsonConverter()));
        services.AddTransient<IAuthorizationHandler, PaymentStoreAuthorizationHandler>();
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static async Task<bool> AuthorizeAsync(ClaimsPrincipal user, object resource, string permission)
    {
        var result = await CreateAuthorizationService().AuthorizeAsync(user, resource, new PaymentStoreAuthorizationRequirement(permission));
        return result.Succeeded;
    }

    private static (PaymentModuleController controller, Mock<IPaymentMethodsService> crudService) CreateController(
        ClaimsPrincipal user,
        params PaymentMethod[] existingMethods)
    {
        var crudService = new Mock<IPaymentMethodsService>();
        crudService
            .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync((IList<string> ids, string _, bool _) => existingMethods.Where(x => ids.Contains(x.Id)).ToList());

        var searchService = new Mock<IPaymentMethodsSearchService>();
        searchService
            .Setup(x => x.SearchAsync(It.IsAny<PaymentMethodsSearchCriteria>(), It.IsAny<bool>()))
            .ReturnsAsync(new PaymentMethodsSearchResult());

        var controller = new PaymentModuleController(
            Mock.Of<IPaymentMethodsRegistrar>(),
            crudService.Object,
            searchService.Object,
            CreateAuthorizationService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } },
        };

        return (controller, crudService);
    }

    private static JsonSerializerSettings CreateJsonSettings()
    {
        if (AbstractTypeFactory<PermissionScope>.AllTypeInfos.All(x => x.Type != typeof(StoreSelectedScope)))
        {
            AbstractTypeFactory<PermissionScope>.RegisterType<StoreSelectedScope>();
        }
        PolymorphJsonConverter.RegisterTypeForDiscriminator(typeof(PermissionScope), nameof(PermissionScope.Type));

        var settings = new JsonSerializerSettings();
        settings.Converters.Add(new PolymorphJsonConverter());
        return settings;
    }
}
