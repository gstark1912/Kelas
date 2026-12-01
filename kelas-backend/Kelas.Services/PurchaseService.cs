using Kelas.Domain.Entities;
using Kelas.Domain.Exceptions;
using Kelas.Domain.Interfaces.Repositories;
using Kelas.Domain.Interfaces.Services;
using Kelas.Domain.Models.Requests;
using Kelas.Domain.Models.Responses;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Kelas.Services;

public class PurchaseService : IPurchaseService
{
    private readonly IMongoClient _client;
    private readonly IMongoDatabase _database;
    private readonly IPurchaseRepository _purchaseRepository;
    private readonly IRawMaterialRepository _rawMaterialRepository;
    private readonly IStockRepository _stockRepository;
    private readonly IStockMovementRepository _stockMovementRepository;
    private readonly ICashMovementRepository _cashMovementRepository;
    private readonly IRawMaterialPriceRepository _rawMaterialPriceRepository;
    private readonly ICashAccountRepository _cashAccountRepository;

    public PurchaseService(
        IMongoClient client,
        IMongoDatabase database,
        IPurchaseRepository purchaseRepository,
        IRawMaterialRepository rawMaterialRepository,
        IStockRepository stockRepository,
        IStockMovementRepository stockMovementRepository,
        ICashMovementRepository cashMovementRepository,
        IRawMaterialPriceRepository rawMaterialPriceRepository,
        ICashAccountRepository cashAccountRepository)
    {
        _client = client;
        _database = database;
        _purchaseRepository = purchaseRepository;
        _rawMaterialRepository = rawMaterialRepository;
        _stockRepository = stockRepository;
        _stockMovementRepository = stockMovementRepository;
        _cashMovementRepository = cashMovementRepository;
        _rawMaterialPriceRepository = rawMaterialPriceRepository;
        _cashAccountRepository = cashAccountRepository;
    }

    public async Task<RevertEligibilityResponse> CanRevertAsync(string id)
    {
        StockReversal.ValidateId(id);
        var purchase = await _purchaseRepository.FindForReversalAsync(id)
            ?? throw new NotFoundException("Purchase", id);
        return await CheckReversalAsync(purchase);
    }

    public async Task RevertAsync(string id)
    {
        StockReversal.ValidateId(id);
        using var session = await _client.StartSessionAsync();
        await session.WithTransactionAsync(async (transaction, _) =>
        {
            var purchase = await _purchaseRepository.FindForReversalAsync(id, transaction)
                ?? throw new NotFoundException("Purchase", id);

            if (purchase.RevertedAt.HasValue)
                return true;

            var eligibility = await CheckReversalAsync(purchase, transaction);
            if (!eligibility.CanRevert)
                throw new BusinessException(eligibility.Reason!);

            var now = DateTime.UtcNow;
            await _purchaseRepository.MarkRevertedAsync(purchase, now, transaction);
            await _stockMovementRepository.CreateAsync(new StockMovement
            {
                ItemType = "RawMaterial",
                ItemId = purchase.RawMaterialId,
                MovementType = "PurchaseReversal",
                Quantity = -purchase.Quantity,
                Date = now,
                ReferenceType = "Purchase",
                ReferenceId = purchase.Id,
                CreatedAt = now
            }, transaction);
            await _stockRepository.IncrementQuantityAsync(
                "RawMaterial", purchase.RawMaterialId.ToString(), -purchase.Quantity, transaction);

            await _cashMovementRepository.CreateAsync(new CashMovement
            {
                CashAccountId = purchase.CashAccountId,
                Type = "income",
                Concept = "Anulación Compra MP",
                Amount = purchase.TotalPrice,
                Date = now,
                Origin = "automatic",
                ReferenceType = "Purchase",
                ReferenceId = purchase.Id,
                CreatedAt = now
            }, transaction);
            await _cashAccountRepository.IncrementBalanceAsync(
                purchase.CashAccountId.ToString(), purchase.TotalPrice, transaction);
            await RevertPriceAsync(purchase, now, transaction);
            return true;
        });
    }

    private async Task<RevertEligibilityResponse> CheckReversalAsync(Purchase purchase, object? session = null)
    {
        if (purchase.RevertedAt.HasValue)
            return new(false, "La compra ya fue anulada.");

        var itemId = purchase.RawMaterialId.ToString();
        var stock = session is null
            ? await _stockRepository.GetByItemAsync("RawMaterial", itemId)
            : await _stockRepository.GetStockInSessionAsync("RawMaterial", itemId, session);
        return StockReversal.Check(stock?.CurrentQuantity ?? 0m, purchase.Quantity);
    }

    private async Task RevertPriceAsync(Purchase purchase, DateTime now, IClientSessionHandle session)
    {
        if (purchase.SkipPriceUpdate)
            return;

        var prices = _database.GetCollection<RawMaterialPrice>("rawMaterialPrices");
        var activePrices = Builders<RawMaterialPrice>.Filter.Where(
            x => x.RawMaterialId == purchase.RawMaterialId && x.RevertedAt == null);
        // Purchases replace the current price in registration order, even when backdated.
        var order = Builders<RawMaterialPrice>.Sort.Descending(x => x.CreatedAt).Descending(x => x.Id);
        var latest = await prices.Find(session, activePrices).Sort(order).FirstOrDefaultAsync();
        await prices.UpdateManyAsync(session, x => x.PurchaseId == purchase.Id,
            Builders<RawMaterialPrice>.Update.Set(x => x.RevertedAt, now));

        if (latest?.PurchaseId != purchase.Id)
            return;

        var previous = await prices.Find(session, activePrices).Sort(order).FirstOrDefaultAsync();
        var rawMaterials = _database.GetCollection<RawMaterial>("rawMaterials");
        await rawMaterials.UpdateOneAsync(session,
            x => x.Id == purchase.RawMaterialId && x.LastPricePerUnit == latest.PricePerUnit,
            Builders<RawMaterial>.Update
                .Set(x => x.LastPricePerUnit, previous?.PricePerUnit ?? 0m)
                .Set(x => x.UpdatedAt, now));
    }

    public async Task<PurchaseResponse> CreateAsync(CreatePurchaseRequest request)
    {
        // Validate inputs
        if (request.Quantity <= 0)
            throw new BusinessException("La cantidad debe ser mayor a 0.");

        if (request.TotalPrice <= 0)
            throw new BusinessException("El precio total debe ser mayor a 0.");

        if (!request.Date.HasValue || request.Date.Value == default)
            throw new BusinessException("La fecha es obligatoria.");

        // Look up raw material
        var rawMaterial = await _rawMaterialRepository.GetByIdAsync(request.RawMaterialId);
        if (rawMaterial is null || !rawMaterial.IsActive)
            throw new NotFoundException("RawMaterial", request.RawMaterialId);

        // Look up cash account
        var cashAccount = await _cashAccountRepository.GetByIdAsync(request.CashAccountId);
        if (cashAccount is null || !cashAccount.IsActive)
            throw new NotFoundException("CashAccount", request.CashAccountId);

        // Calculate price per unit
        var pricePerUnit = request.TotalPrice / request.Quantity;

        // Start transaction
        using var session = await _client.StartSessionAsync();
        session.StartTransaction();
        try
        {
            // a. Create Purchase entity
            var purchase = new Purchase
            {
                RawMaterialId = rawMaterial.Id,
                Quantity = request.Quantity,
                TotalPrice = request.TotalPrice,
                PricePerUnit = pricePerUnit,
                Date = request.Date.Value,
                Supplier = request.Supplier,
                CashAccountId = ObjectId.Parse(request.CashAccountId),
                Notes = request.Notes,
                SkipPriceUpdate = request.SkipPriceUpdate,
                CreatedAt = DateTime.UtcNow
            };
            var createdPurchase = await _purchaseRepository.CreateAsync(purchase, session);

            // b. Update raw material's LastPricePerUnit (skip if flagged as special purchase)
            if (!request.SkipPriceUpdate)
            {
                var rawMaterialsCollection = _database.GetCollection<RawMaterial>("rawMaterials");
                var rmFilter = Builders<RawMaterial>.Filter.Eq(x => x.Id, rawMaterial.Id);
                var rmUpdate = Builders<RawMaterial>.Update
                    .Set(x => x.LastPricePerUnit, pricePerUnit)
                    .Set(x => x.UpdatedAt, DateTime.UtcNow);
                await rawMaterialsCollection.UpdateOneAsync(session, rmFilter, rmUpdate);

                // c. Create RawMaterialPrice record
                var rawMaterialPrice = new RawMaterialPrice
                {
                    RawMaterialId = rawMaterial.Id,
                    PricePerUnit = pricePerUnit,
                    DateFrom = request.Date.Value,
                    PurchaseId = createdPurchase.Id,
                    CreatedAt = DateTime.UtcNow
                };
                await _rawMaterialPriceRepository.CreateAsync(rawMaterialPrice, session);
            }

            // d. Create StockMovement
            var stockMovement = new StockMovement
            {
                ItemType = "RawMaterial",
                ItemId = rawMaterial.Id,
                MovementType = "PurchaseEntry",
                Quantity = request.Quantity,
                Date = request.Date.Value,
                ReferenceType = "Purchase",
                ReferenceId = createdPurchase.Id,
                CreatedAt = DateTime.UtcNow
            };
            await _stockMovementRepository.CreateAsync(stockMovement, session);

            // e. Increment stock quantity
            await _stockRepository.IncrementQuantityAsync("RawMaterial", rawMaterial.Id.ToString(), request.Quantity, session);

            // f. Create CashMovement
            var cashMovement = new CashMovement
            {
                CashAccountId = ObjectId.Parse(request.CashAccountId),
                Type = "expense",
                Concept = "Compra MP",
                Amount = request.TotalPrice,
                Description = $"Compra de {rawMaterial.Name}",
                Date = request.Date.Value,
                Origin = "automatic",
                ReferenceType = "Purchase",
                ReferenceId = createdPurchase.Id,
                CreatedAt = DateTime.UtcNow
            };
            await _cashMovementRepository.CreateAsync(cashMovement, session);

            // g. Decrement cash balance
            await _cashAccountRepository.DecrementBalanceAsync(request.CashAccountId, request.TotalPrice, session);

            // Commit transaction
            await session.CommitTransactionAsync();

            // Return response
            return MapToResponse(createdPurchase, rawMaterial.Name, cashAccount.Name);
        }
        catch
        {
            await session.AbortTransactionAsync();
            throw;
        }
    }

    public async Task<List<PurchaseResponse>> GetByRawMaterialAsync(string rawMaterialId)
    {
        var purchases = await _purchaseRepository.GetByRawMaterialIdAsync(rawMaterialId);

        if (purchases.Count == 0)
            return new List<PurchaseResponse>();

        // Load raw material once
        var rawMaterial = await _rawMaterialRepository.GetByIdAsync(rawMaterialId);
        var rawMaterialName = rawMaterial?.Name ?? string.Empty;

        // Load all unique cash accounts
        var cashAccountIds = purchases.Select(p => p.CashAccountId.ToString()).Distinct().ToList();
        var cashAccountNames = new Dictionary<string, string>();
        foreach (var cashAccountId in cashAccountIds)
        {
            var account = await _cashAccountRepository.GetByIdAsync(cashAccountId);
            cashAccountNames[cashAccountId] = account?.Name ?? string.Empty;
        }

        return purchases.Select(p =>
        {
            cashAccountNames.TryGetValue(p.CashAccountId.ToString(), out var cashAccountName);
            return MapToResponse(p, rawMaterialName, cashAccountName ?? string.Empty);
        }).ToList();
    }

    private static PurchaseResponse MapToResponse(Purchase purchase, string rawMaterialName, string cashAccountName) => new()
    {
        Id = purchase.Id.ToString(),
        RawMaterialId = purchase.RawMaterialId.ToString(),
        RawMaterialName = rawMaterialName,
        Quantity = purchase.Quantity,
        TotalPrice = purchase.TotalPrice,
        PricePerUnit = purchase.PricePerUnit,
        Date = purchase.Date,
        Supplier = purchase.Supplier,
        CashAccountId = purchase.CashAccountId.ToString(),
        CashAccountName = cashAccountName,
        Notes = purchase.Notes,
        CreatedAt = purchase.CreatedAt
    };
}
