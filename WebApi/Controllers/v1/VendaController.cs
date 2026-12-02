using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using WebApi.Application.ViewModel;
using WebApi.Domain.Model;
using WebApi.infrastructure;

namespace WebApi.Controllers.v1
{
    [Authorize]
    [ApiController]
    [Route("api/v{version:apiVersion}/venda")]
    [ApiVersion("1.0")]
    public class VendaController : ControllerBase
    {
        private readonly Context _db;
        private readonly ILogger<VendaController> _logger;

        public VendaController(Context db, ILogger<VendaController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            _logger.LogInformation("Buscando vendas.");

            var vendas = await (from v in _db.Vendas
                                join vendedor in _db.Vendedores on v.VendedorId equals vendedor.Id
                                where vendedor.Situacao == "Ativo" && v.DtExclusao == null
                                select new VendaVM
                                {
                                    Id = v.Id,
                                    Descricao = v.Descricao,
                                    Valor = v.Valor,
                                    VendedorNome = vendedor.NomeCompleto,
                                    VendedorId = v.VendedorId,
                                    DtInclusao = v.DtInclusao,
                                    DtAlteracao = v.DtAlteracao,
                                    DtExclusao = v.DtExclusao
                                }).ToListAsync();

            if (vendas.Count == 0)
                return NotFound("Lista de vendas vazia.");

            _logger.LogInformation("Retornando {QuantidadeVendas} vendas.", vendas.Count);
            return Ok(vendas);
        }


        [HttpGet]
        [Route("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            _logger.LogInformation("Buscando venda {VendaId}.", id);
            var venda = await _db.Vendas.FirstOrDefaultAsync(v => v.Id == id);

            if (venda == null)
                return NotFound("Venda inexistente.");
            if (venda.DtExclusao.HasValue)
                return NotFound("Venda inexistente.");

            _logger.LogInformation("Venda {VendaId} retornada.", id);
            return Ok(venda);
        }


        [HttpPost]
        public async Task<IActionResult> Add(Venda venda)
        {
            _logger.LogInformation("Adicionando venda.");

            if (venda == null)
                return BadRequest("Venda não pode ser nula.");
            if (IsFutureSaleDate(venda.DtInclusao))
                return BadRequest("A data da venda não pode ser futura.");

            var vendedor = await _db.Vendedores
                .FirstOrDefaultAsync(v => v.Id == venda.VendedorId);
            if (vendedor == null)
                return NotFound("Vendedor inexistente.");

            if (venda.Valor <= 0)
                return BadRequest("O valor da venda deve ser maior que zero.");
            if (vendedor.Situacao != "Ativo")
                return BadRequest("Somente vendedores ativos podem receber novas vendas.");
            if (string.IsNullOrWhiteSpace(venda.Descricao))
                return BadRequest("A descrição da venda é obrigatória.");

            venda.Id = null;
            venda.DtAlteracao = null;
            venda.DtExclusao = null;
            if (venda.DtInclusao == default)
                venda.DtInclusao = DateTime.UtcNow;

            await _db.Vendas.AddAsync(venda);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Venda {VendaId} adicionada.", venda.Id);
            return Ok();
        }

        [HttpPut]
        public async Task<IActionResult> Update(Venda venda)
        {
            _logger.LogInformation("Atualizando venda {VendaId}.", venda?.Id);

            if (venda == null)
                return BadRequest("Venda não pode ser nula.");
            if (IsFutureSaleDate(venda.DtInclusao))
                return BadRequest("A data da venda não pode ser futura.");

            var vendaAtual = await _db.Vendas.FindAsync(venda.Id);
            if (vendaAtual == null)
                return NotFound("Venda inexistente.");
            if (vendaAtual.DtExclusao.HasValue)
                return NotFound("Venda inexistente.");

            var vendedor = await _db.Vendedores.FindAsync(venda.VendedorId);
            if (vendedor == null)
                return NotFound("Vendedor relacionado à venda não encontrado.");
            if (vendedor.Situacao != "Ativo")
                return BadRequest("Somente vendedores ativos podem ser vinculados à venda.");
            if (venda.Valor <= 0)
                return BadRequest("O valor da venda deve ser maior que zero.");
            if (string.IsNullOrWhiteSpace(venda.Descricao))
                return BadRequest("A descrição da venda é obrigatória.");

            vendaAtual.Valor = venda.Valor;
            vendaAtual.Descricao = venda.Descricao;
            vendaAtual.VendedorId = venda.VendedorId;
            if (venda.DtInclusao != default)
                vendaAtual.DtInclusao = venda.DtInclusao;
            vendaAtual.DtAlteracao = DateTime.UtcNow;

            _db.Vendas.Update(vendaAtual);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Venda {VendaId} atualizada.", venda.Id);
            return Ok();
        }


        [HttpDelete]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            _logger.LogInformation("Inativando venda {VendaId}.", id);

            var venda = await _db.Vendas.FindAsync(id);

            if (venda == null)
                return NotFound("Venda inexistente.");
            if (venda.DtExclusao.HasValue)
                return NotFound("Venda inexistente.");

            venda.DtExclusao = DateTime.UtcNow;

            _db.Vendas.Update(venda);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Venda {VendaId} inativada.", id);
            return Ok();
        }

        private static bool IsFutureSaleDate(DateTime date)
        {
            var localDate = date.Kind == DateTimeKind.Utc ? date.ToLocalTime() : date;
            return localDate.Date > DateTime.Today;
        }

    }
}
