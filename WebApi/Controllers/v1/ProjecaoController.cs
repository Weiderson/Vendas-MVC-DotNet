using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using WebApi.Domain.Model;
using WebApi.infrastructure;

namespace WebApi.Controllers.v1
{
    [Authorize]
    [ApiController]
    [Route("api/v{version:apiVersion}/projecao")]
    [ApiVersion("1.0")]
    public class ProjecaoController : ControllerBase
    {
        private readonly Context _db;
        private readonly ILogger<ProjecaoController> _logger;

        public ProjecaoController(Context db, ILogger<ProjecaoController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            _logger.LogInformation("Buscando projeções.");

            var projecoes = await _db.Projecoes.ToListAsync();

            if (projecoes.Count == 0)
                return NotFound("Lista de projeções vazia.");

            _logger.LogInformation("Retornando {QuantidadeProjecoes} projeções.", projecoes.Count);
            return Ok(projecoes);
        }


        [HttpGet]
        [Route("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            _logger.LogInformation("Buscando projeção {ProjecaoId}.", id);
            var projecao = await _db.Projecoes.FirstOrDefaultAsync(p => p.Id == id);

            if (projecao == null)
                return NotFound("Projeção inexistente.");

            _logger.LogInformation("Projeção {ProjecaoId} retornada.", id);
            return Ok(projecao);
        }

        [HttpGet("ano/{ano:int}")]
        public async Task<IActionResult> GetByYear(int ano, CancellationToken cancellationToken)
        {
            if (ano is < 1 or > 9998)
                return BadRequest("Ano inválido.");

            var anoTexto = ano.ToString(CultureInfo.InvariantCulture);
            var projecao = await _db.Projecoes.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Ano == anoTexto && p.DtExclusao == null, cancellationToken);

            return Ok(new { ano = anoTexto, existe = projecao != null, valor = projecao?.Valor });
        }

        [HttpPut("ano/{ano:int}")]
        public async Task<IActionResult> SaveByYear(
            int ano, [FromBody] MetaAnualRequest request, CancellationToken cancellationToken)
        {
            if (ano is < 1 or > 9998 || request.Valor is <= 0 or > int.MaxValue)
                return BadRequest("Informe um ano válido e uma meta inteira entre 1 e 2.147.483.647.");

            var anoTexto = ano.ToString(CultureInfo.InvariantCulture);
            var atualizadas = await _db.Projecoes
                .Where(p => p.Ano == anoTexto && p.DtExclusao == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.Valor, request.Valor)
                    .SetProperty(p => p.DtAlteracao, DateTime.UtcNow), cancellationToken);
            if (atualizadas == 0)
            {
                if (await _db.Projecoes.AnyAsync(p => p.Ano == anoTexto && p.DtExclusao != null, cancellationToken))
                    return Conflict("Já existe uma projeção excluída para este ano.");
                return NotFound("Projeção inexistente.");
            }

            return NoContent();
        }

        public sealed class MetaAnualRequest
        {
            public long Valor { get; set; }
        }


        [HttpPost]
        public async Task<IActionResult> Add(Projecao projecao)
        {
            _logger.LogInformation("Adicionando projeção.");

            if (projecao == null)
                return BadRequest("Projeção não pode ser nula.");

            if (projecao.Valor <= 0)
                return BadRequest("O valor da projeção deve ser maior que zero.");

            if (projecao.Ano.Length != 4)
                return BadRequest("O ano deve possuir quatro algarismos.");

            var projecaoExistente = await _db.Projecoes
                .FirstOrDefaultAsync(p => p.Ano == projecao.Ano);
            if (projecaoExistente != null)
                return BadRequest($"Já existe uma projeção para o ano {projecao.Ano}.");

            projecao.Id = null;

            await _db.Projecoes.AddAsync(projecao);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
            {
                _logger.LogWarning(ex, "Conflito ao cadastrar a projeção do ano {Ano}.", projecao.Ano);
                return Conflict("Já existe uma projeção para este ano.");
            }

            _logger.LogInformation("Projeção {ProjecaoId} adicionada.", projecao.Id);
            return Ok();
        }

        [HttpPut]
        public async Task<IActionResult> Update(Projecao projecao)
        {
            _logger.LogInformation("Atualizando projeção {ProjecaoId}.", projecao?.Id);

            if (projecao == null)
                return BadRequest("Projeção não pode ser nula.");

            if (projecao.Ano.Length != 4)
                return BadRequest("O ano deve possuir quatro algarismos.");

            var projecaoAtual = await _db.Projecoes.FindAsync(projecao.Id);
            if (projecaoAtual == null)
                return NotFound("Projeção inexistente.");

            projecaoAtual.Ano = projecao.Ano;
            projecaoAtual.Valor = projecao.Valor;
            projecaoAtual.DtAlteracao = DateTime.UtcNow;

            _db.Projecoes.Update(projecaoAtual);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Projeção {ProjecaoId} atualizada.", projecao.Id);
            return Ok();
        }


        [HttpDelete]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            _logger.LogInformation("Inativando projeção {ProjecaoId}.", id);

            var projecao = await _db.Projecoes.FindAsync(id);

            if (projecao == null)
                return NotFound("Projeção inexistente.");

            projecao.DtExclusao = DateTime.UtcNow;
            _db.Projecoes.Update(projecao);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Projeção {ProjecaoId} inativada.", id);
            return Ok();
        }

    }
}
