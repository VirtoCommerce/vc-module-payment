using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MockQueryable.Moq;
using Moq;
using VirtoCommerce.PaymentModule.Core.Exceptions;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Model;
using VirtoCommerce.Platform.Core.Domain;
using VirtoCommerce.PaymentModule.Data.Repositories;
using VirtoCommerce.PaymentModule.Data.Services;
using VirtoCommerce.Platform.Caching;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.Settings;
using Xunit;

namespace VirtoCommerce.Payment.Tests;

public class PaymentMethodsServiceIdCaseTests
{
    private const string ExistingId = "b-guid";

    [Fact]
    public async Task SaveChanges_IdDiffersOnlyInCaseFromSavedMethod_Throws()
    {
        // Arrange
        var repositoryMock = CreateRepositoryMock();
        var (registrar, _) = CreateService(repositoryMock);
        registrar.RegisterPaymentMethod(() => new TestPaymentMethod(nameof(TestPaymentMethod)));
        var crudService = (IPaymentMethodsService)registrar;
        var paymentMethod = new TestPaymentMethod(nameof(TestPaymentMethod)) { Id = ExistingId.ToUpperInvariant(), StoreId = "A" };

        // Act
        var act = () => crudService.SaveChangesAsync([paymentMethod]);

        // Assert
        await Assert.ThrowsAsync<PaymentMethodIdConflictException>(act);
        repositoryMock.Verify(x => x.Add(It.IsAny<StorePaymentMethodEntity>()), Times.Never);
    }

    [Fact]
    public async Task SaveChanges_NewIdWithoutCaseVariant_IsAdded()
    {
        // Arrange
        var repositoryMock = CreateRepositoryMock();
        var (registrar, _) = CreateService(repositoryMock);
        registrar.RegisterPaymentMethod(() => new TestPaymentMethod(nameof(TestPaymentMethod)));
        var crudService = (IPaymentMethodsService)registrar;
        var paymentMethod = new TestPaymentMethod(nameof(TestPaymentMethod)) { Id = "another-id", StoreId = "A" };

        // Act
        await crudService.SaveChangesAsync([paymentMethod]);

        // Assert
        repositoryMock.Verify(x => x.Add(It.IsAny<StorePaymentMethodEntity>()), Times.Once);
    }

    private static Mock<IPaymentRepository> CreateRepositoryMock()
    {
        var entities = new List<StorePaymentMethodEntity>
        {
            new() { Id = ExistingId, Code = nameof(TestPaymentMethod), TypeName = nameof(TestPaymentMethod), StoreId = "B" },
        };

        var repositoryMock = CreateRepositoryMock(entities);
        repositoryMock.Setup(x => x.UnitOfWork).Returns(new Mock<IUnitOfWork>().Object);

        return repositoryMock;
    }

    private static Mock<IPaymentRepository> CreateRepositoryMock(List<StorePaymentMethodEntity> paymentsInDb)
    {
        var paymentRepository = new Mock<IPaymentRepository>();
        paymentRepository.Setup(x => x.PaymentMethods).Returns(paymentsInDb.BuildMockDbSet().Object);
        paymentRepository
            .Setup(x => x.GetByIdsAsync(It.IsAny<IList<string>>(), It.IsAny<string>()))
            .ReturnsAsync((IList<string> ids, string _) => paymentsInDb.Where(x => ids.Contains(x.Id)).ToList());

        return paymentRepository;
    }

    private static (IPaymentMethodsRegistrar, PaymentMethodsSearchService) CreateService(Mock<IPaymentRepository> paymentRepositoryMock)
    {
        var factory = () => paymentRepositoryMock.Object;
        var memoryCache = new MemoryCache(Options.Create(new MemoryCacheOptions()));
        var platformMemoryCache = new PlatformMemoryCache(memoryCache, Options.Create(new CachingOptions()), new Mock<ILogger<PlatformMemoryCache>>().Object);
        var eventPublisher = new Mock<IEventPublisher>();
        var settingsManager = new Mock<ISettingsManager>();
        var crudService = new PaymentMethodsService(factory, platformMemoryCache, eventPublisher.Object, settingsManager.Object);
        var searchService = new PaymentMethodsSearchService(factory, platformMemoryCache, crudService, Options.Create(new Platform.Core.GenericCrud.CrudOptions()), settingsManager.Object, eventPublisher.Object);

        return (crudService, searchService);
    }
}
