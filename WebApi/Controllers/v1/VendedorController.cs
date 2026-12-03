using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApi.Domain.Model;
using WebApi.infrastructure;
using WebApi.Contracts;

namespace WebApi.Controllers.v1
{
    [Authorize]
    [ApiController]
    [Route("api/v{version:apiVersion}/vendedor")]
    [ApiVersion("1.0")]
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
        public async Task<IActionResult> Get(
            [FromQuery] bool incluirInativos = false,
            [FromQuery] int? pagina = null,
            [FromQuery] int? tamanhoPagina = null)
        {
            _logger.LogInformation("Buscando vendedores. Incluir inativos: {IncluirInativos}.", incluirInativos);
            var consulta = _db.Vendedores
                .AsNoTracking()
                .Where(v => incluirInativos || v.Situacao == "Ativo");
            if (pagina.HasValue || tamanhoPagina.HasValue)
            {
                var paginaAtual = Math.Max(pagina ?? 1, 1);
                var tamanhoAtual = Math.Clamp(tamanhoPagina ?? 50, 1, 200);
                consulta = consulta
                    .Skip((paginaAtual - 1) * tamanhoAtual)
                    .Take(tamanhoAtual);
            }
            var vendedores = await consulta.ToListAsync();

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


        [HttpPost]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Add(Vendedor vendedor)
        {
            _logger.LogInformation("Adicionando vendedor.");

            if (vendedor == null)
                return BadRequest("Vendedor não pode ser nulo.");

            if (vendedor.DocumentoTipo.Trim().Equals("CPF", StringComparison.OrdinalIgnoreCase)
                && !Cpf.IsValid(vendedor.DocumentoNumero))
                return BadRequest("CPF inválido. Informe 11 dígitos ou use o formato 000.000.000-00.");

            vendedor.Id = null;

            await _db.Vendedores.AddAsync(vendedor);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Vendedor {VendedorId} adicionado.", vendedor.Id);
            return Ok();
        }

        [HttpPut]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Update(Vendedor vendedor, [FromQuery] bool preservarSituacao = false)
        {
            _logger.LogInformation("Atualizando vendedor {VendedorId}.", vendedor?.Id);

            if (vendedor == null)
                return BadRequest("Vendedor não pode ser nulo.");

            if (vendedor.DocumentoTipo.Trim().Equals("CPF", StringComparison.OrdinalIgnoreCase)
                && !Cpf.IsValid(vendedor.DocumentoNumero))
                return BadRequest("CPF inválido. Informe 11 dígitos ou use o formato 000.000.000-00.");

            var vendedorAtual = await _db.Vendedores.FindAsync(vendedor.Id);
            if (vendedorAtual == null)
                return NotFound("Vendedor inexistente.");

            vendedorAtual.NomeCompleto = vendedor.NomeCompleto;
            vendedorAtual.DocumentoTipo = vendedor.DocumentoTipo;
            vendedorAtual.DocumentoNumero = vendedor.DocumentoNumero;
            vendedorAtual.Telefone = vendedor.Telefone;
            vendedorAtual.Relacionamento = vendedor.Relacionamento;
            if (!preservarSituacao)
                vendedorAtual.Situacao = vendedor.Situacao;
            vendedorAtual.Email = vendedor.Email;
            vendedorAtual.DtAlteracao = DateTime.UtcNow;

            _db.Vendedores.Update(vendedorAtual);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Vendedor {VendedorId} atualizado.", vendedor.Id);
            return Ok();
        }


        [HttpPatch("{id:long}/status")]
        [Authorize(Roles = "Administrador")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateStatus(
            long id,
            [FromBody] VendedorStatusRequest request,
            CancellationToken cancellationToken)
        {
            var vendedor = await _db.Vendedores.FindAsync(
                [id],
                cancellationToken);
            if (vendedor == null)
                return NotFound(new { message = "Vendedor inexistente." });

            if (!request.Ativo.HasValue)
                return BadRequest("O campo 'ativo' é obrigatório.");

            var deveFicarAtivo = request.Ativo.Value;
            var estaAtivo = vendedor.Situacao
                .Equals("Ativo", StringComparison.OrdinalIgnoreCase);
            if (deveFicarAtivo == estaAtivo)
                return NoContent();

            vendedor.DtExclusao = deveFicarAtivo ? null : DateTime.UtcNow;
            vendedor.DtAlteracao = DateTime.UtcNow;
            vendedor.Situacao = deveFicarAtivo ? "Ativo" : "Inativo";
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Status do vendedor {VendedorId} atualizado para {Status}.",
                id,
                deveFicarAtivo ? "ativo" : "inativo");

            return NoContent();
        }

        [HttpDelete]
        [Authorize(Roles = "Administrador")]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            _logger.LogInformation("Registrando exclusão lógica do vendedor {VendedorId}.", id);

            var vendedor = await _db.Vendedores.FindAsync(id);

            if (vendedor == null)
                return NotFound("Vendedor inexistente.");

            vendedor.DtExclusao = DateTime.UtcNow;
            vendedor.DtAlteracao = DateTime.UtcNow;
            _db.Vendedores.Update(vendedor);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Exclusão lógica do vendedor {VendedorId} registrada.", id);
            return Ok();
        }

    }
}
