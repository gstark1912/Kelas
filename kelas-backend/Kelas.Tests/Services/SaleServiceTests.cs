using Kelas.Domain.Entities;
using Kelas.Domain.Exceptions;
using Kelas.Domain.Interfaces.Repositories;
using Kelas.Domain.Interfaces.Services;
using Kelas.Domain.Models.Requests;
using Kelas.Services;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace Kelas.Tests.Services;

public class SaleServiceTests
{
    private readonly Mock<IMongoClient> _client = new();
    private readonly Mock<IClientSessionHandle> _session = new();
    private readonly Mock<ISaleRepository> _sales = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IRawMaterialRepository> _materials = new();
    private readonly Mock<IStockAdjustmentService> _stock = new();
    private readonly Mock<ICashAccountRepository> _accounts = new();
    private readonly Mock<ICashMovementRepository> _cash = new();
    private readonly ObjectId _saleId = ObjectId.GenerateNewId();
    private readonly ObjectId _productId = ObjectId.GenerateNewId();
    private readonly ObjectId _accountId = ObjectId.GenerateNewId();
    private readonly SaleService _service;

    public SaleServiceTests()
    {
        _client.Setup(x => x.StartSessionAsync(It.IsAny<ClientSessionOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(_session.Object);
        _products.Setup(x => x.GetByIdsAsync(It.IsAny<IEnumerable<ObjectId>>()))
            .ReturnsAsync(new List<Product> { new() { Id = _productId, ListPrice = 40000m } });
        _materials.Setup(x => x.GetByIdsAsync(It.IsAny<IEnumerable<ObjectId>>()))
            .ReturnsAsync(new List<RawMaterial>());
        _stock.Setup(x => x.GetStockByItemsAsync("FinishedProduct", It.IsAny<IEnumerable<ObjectId>>()))
            .ReturnsAsync(new List<Stock> { new() { ItemId = _productId, CurrentQuantity = 5m } });
        _accounts.Setup(x => x.GetByIdAsync(_accountId.ToString()))
            .ReturnsAsync(new CashAccount { Id = _accountId, Name = "Mercado Pago" });
        _sales.Setup(x => x.CreateAsync(It.IsAny<Sale>(), _session.Object))
            .ReturnsAsync((Sale sale, object? _) =>
            {
                sale.Id = _saleId;
                return sale;
            });
        _service = new SaleService(_client.Object, _sales.Object, _products.Object, _materials.Object,
            _stock.Object, _accounts.Object, _cash.Object);
    }

    [Theory]
    [InlineData("Mercado Pago", "Mercado Pago")]
    [InlineData("Efectivo", "Efectivo")]
    [InlineData("Transferencia", "Banco")]
    public async Task RegistersGrossIncomeAndChannelCostInTheSameTransaction(string paymentMethod, string accountName)
    {
        _accounts.Setup(x => x.GetByIdAsync(_accountId.ToString()))
            .ReturnsAsync(new CashAccount { Id = _accountId, Name = accountName });
        var request = Request(20m);
        request.PaymentMethod = paymentMethod;
        var sale = await _service.CreateAsync(request);

        Assert.Equal(56400m, sale.GrossIncome);
        Assert.Equal(10000m, sale.ChannelCostAmount);
        Assert.Equal(46400m, sale.NetCollectedAmount);
        Assert.Equal(40000m, sale.NetProfit);
        Assert.Equal(40000m, Assert.Single(sale.Items).UnitPrice);
        _cash.Verify(x => x.CreateAsync(It.Is<CashMovement>(m =>
            m.Type == "income" && m.Amount == 56400m && m.ReferenceId == _saleId), _session.Object), Times.Once);
        _cash.Verify(x => x.CreateAsync(It.Is<CashMovement>(m =>
            m.Type == "expense" && m.Amount == 10000m && m.ReferenceId == _saleId), _session.Object), Times.Once);
        _accounts.Verify(x => x.IncrementBalanceAsync(_accountId.ToString(), 46400m, _session.Object), Times.Once);
        _stock.Verify(x => x.RegisterMovementAsync("FinishedProduct", _productId, "SaleOutput", -1m,
            It.IsAny<DateTime>(), "Sale", _saleId, null, null, _session.Object), Times.Once);
        _session.Verify(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AbortsTransactionWhenCommissionWriteFails()
    {
        _cash.Setup(x => x.CreateAsync(It.Is<CashMovement>(m => m.Type == "expense"), _session.Object))
            .ThrowsAsync(new InvalidOperationException());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(Request(20m)));

        _session.Verify(x => x.AbortTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _session.Verify(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _accounts.Verify(x => x.IncrementBalanceAsync(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<object>()), Times.Never);
    }

    [Theory]
    [InlineData("Mercado Pago")]
    [InlineData("Efectivo")]
    [InlineData("Transferencia")]
    public async Task RejectsInvalidRateBeforeOpeningTransaction(string paymentMethod)
    {
        var request = Request(100m);
        request.PaymentMethod = paymentMethod;
        await Assert.ThrowsAsync<BusinessException>(() => _service.CreateAsync(request));
        _client.Verify(x => x.StartSessionAsync(It.IsAny<ClientSessionOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RejectsOtherCashAccountsForMercadoPago()
    {
        _accounts.Setup(x => x.GetByIdAsync(_accountId.ToString()))
            .ReturnsAsync(new CashAccount { Id = _accountId, Name = "Efectivo" });

        await Assert.ThrowsAsync<BusinessException>(() => _service.CreateAsync(Request(20m)));
        _client.Verify(x => x.StartSessionAsync(It.IsAny<ClientSessionOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private CreateSaleRequest Request(decimal rate) => new()
    {
        Date = DateTime.UtcNow,
        Channel = "Instagram",
        PaymentMethod = "Mercado Pago",
        CashAccountId = _accountId.ToString(),
        Items = new() { new() { ProductId = _productId.ToString(), Quantity = 1m } },
        ShippingCost = 6400m,
        ChannelCostPercent = rate
    };
}
