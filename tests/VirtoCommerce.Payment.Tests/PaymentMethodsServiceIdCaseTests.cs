using System.Collections.Generic;
using System.Threading.Tasks;
using Moq;
using VirtoCommerce.PaymentModule.Core.Exceptions;
using VirtoCommerce.PaymentModule.Core.Services;
using VirtoCommerce.PaymentModule.Data.Model;
using VirtoCommerce.Platform.Core.Domain;
using VirtoCommerce.PaymentModule.Data.Repositories;
using Xunit;

namespace VirtoCommerce.Payment.Tests;

[Collection(PaymentMethodTypesCollection.Name)]
public class PaymentMethodsServiceIdCaseTests
{
    private const string ExistingId = "b-guid";

    [Fact]
    public async Task SaveChanges_IdDiffersOnlyInCaseFromSavedMethod_Throws()
    {
        // Arrange
        var repositoryMock = CreateRepositoryMock();
        var (registrar, _) = PaymentSearchServiceUnitTests.CreateService(repositoryMock);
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
        var (registrar, _) = PaymentSearchServiceUnitTests.CreateService(repositoryMock);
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

        var repositoryMock = PaymentSearchServiceUnitTests.CreateRepositoryMock(entities);
        repositoryMock.Setup(x => x.UnitOfWork).Returns(new Mock<IUnitOfWork>().Object);

        return repositoryMock;
    }
}
