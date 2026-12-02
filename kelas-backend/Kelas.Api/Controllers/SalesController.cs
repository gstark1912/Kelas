using Kelas.Api.Middleware;
using Kelas.Domain.Interfaces.Services;
using Kelas.Domain.Models.Requests;
using Kelas.Domain.Models.Responses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kelas.Api.Controllers;

[ApiController]
[Route("api/sales")]
[Authorize]
public class SalesController : ControllerBase
{
    private readonly ISaleService _service;

    public SalesController(ISaleService service)
    {
        _service = service;
    }

    [HttpGet]
    [IntegrationRead]
    public async Task<ActionResult<List<SaleResponse>>> GetAll(
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] string? channel,
        [FromQuery] string? paymentMethod)
    {
        var result = await _service.GetByFiltersAsync(dateFrom, dateTo, channel, paymentMethod);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [IntegrationRead]
    public async Task<ActionResult<SaleResponse>> GetById(string id)
    {
        var result = await _service.GetByIdAsync(id);
        return Ok(result);
    }

    [HttpGet("{id}/reversal")]
    public async Task<ActionResult<RevertEligibilityResponse>> CanRevert(string id)
    {
        return Ok(await _service.CanRevertAsync(id));
    }

    [HttpPost("{id}/reversal")]
    public async Task<IActionResult> Revert(string id)
    {
        await _service.RevertAsync(id);
        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<SaleResponse>> Create([FromBody] CreateSaleRequest request)
    {
        var result = await _service.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }
}
