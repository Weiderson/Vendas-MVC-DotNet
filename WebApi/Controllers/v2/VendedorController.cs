using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using WebApi.Domain.Model;
using WebApi.infrastructure;

namespace WebApi.Controllers.v2
{
    [Authorize]
    [ApiController]
    [Route("api/v{version:apiVersion}/vendedor")]
    [ApiVersion("2.0")]
    [SwaggerResponse(200, "OK", typeof(Vendedor))]
    public class VendedorController : ControllerBase
    {
        private readonly Context _db;
        private readonly ILogger<VendedorController> _logger;

        public VendedorController(Context db, ILogger<VendedorController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            _logger.LogInformation("Buscando vendedores ativos.");

            var vendedores = await _db.Vendedores
                .Where(v => v.Situacao == "Ativo")
                .ToListAsync();

            if (vendedores.Count == 0)
                return NotFound("Lista de vendedores vazia.");

            _logger.LogInformation("Retornando {QuantidadeVendedores} vendedores.", vendedores.Count);
            return Ok(vendedores);
        }


        [HttpGet]
        [Route("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            _logger.LogInformation("Buscando vendedor {VendedorId}.", id);
            var vendedor = await _db.Vendedores.FirstOrDefaultAsync(v => v.Id == id);

            if (vendedor == null)
                return NotFound("Vendedor inexistente.");

            _logger.LogInformation("Vendedor {VendedorId} retornado.", id);
            return Ok(vendedor);
        }


        [HttpDelete]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            _logger.LogInformation("Excluindo fisicamente o vendedor {VendedorId}.", id);

            var vendedor = await _db.Vendedores.FindAsync(id);

            if (vendedor == null)
                return NotFound("Vendedor inexistente.");

            var quantidadeVendas = await _db.Vendas
                .Where(v => v.VendedorId == id)
                .CountAsync();

            if (quantidadeVendas > 0)
                return Conflict("O vendedor possui vendas e não pode ser excluído fisicamente.");

            if (await _db.Fotos.AnyAsync(foto => foto.VendedorId == id))
                return Conflict("O vendedor possui fotos e não pode ser excluído fisicamente.");

            _db.Vendedores.Entry(vendedor).State = EntityState.Deleted;
            await _db.SaveChangesAsync();

            _logger.LogInformation("Vendedor {VendedorId} excluído fisicamente.", id);
            return Ok();
        }


    }
}
