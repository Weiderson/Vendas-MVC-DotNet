using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using WebApi.Application.ViewModel;
using WebApi.Domain.Model;
using WebApi.infrastructure;

namespace WebApi.Controllers.v3
{
    [Authorize]
    [ApiController]
    [Route("api/v{version:apiVersion}/foto")]
    [ApiVersion("3.0")]
    [SwaggerResponse(200, "OK", typeof(FotoVM))]
    public class FotoController : ControllerBase
    {
        private readonly Context _db;
        private readonly ILogger<FotoController> _logger;

        public FotoController(Context db, ILogger<FotoController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            _logger.LogInformation("Buscando fotos.");

            var fotos = await _db.Fotos.ToListAsync();

            if (fotos.Count == 0)
                return NotFound("Lista de fotos vazia.");

            _logger.LogInformation("Retornando {QuantidadeFotos} fotos.", fotos.Count);
            return Ok(fotos);
        }


        [HttpGet]
        [Route("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            _logger.LogInformation("Buscando foto do vendedor {VendedorId}.", id);

            var foto = await _db.Fotos.FirstOrDefaultAsync(f => f.VendedorId == id);

            if (foto == null)
                return NotFound("Foto inexistente.");

            _logger.LogInformation("Foto do vendedor {VendedorId} retornada.", id);
            return Ok(foto);
        }


        [HttpDelete]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            _logger.LogInformation("Excluindo foto {FotoId}.", id);

            var foto = await _db.Fotos.FindAsync(id);

            if (foto == null)
                return NotFound("Foto inexistente.");

            _db.Fotos.Remove(foto);
            await _db.SaveChangesAsync();

            _logger.LogInformation("Foto {FotoId} excluída.", id);
            return Ok();
        }


        [HttpPost]
        [Route("Upload")]
        [RequestSizeLimit(5_500_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
        public async Task<IActionResult> Upload([FromForm] FotoVM foto)
        {
            if (foto.VendedorId <= 0)
                return BadRequest("VendedorId inválido.");

            if (foto.File is not { Length: > 0 } file)
                return BadRequest("É necessário enviar um arquivo de imagem.");

            var validationError = await ValidateFileAsync(file);
            if (validationError != null)
                return validationError;

            var vendedor = await _db.Vendedores.FindAsync(foto.VendedorId);
            if (vendedor == null || !vendedor.Situacao.Equals("Ativo", StringComparison.OrdinalIgnoreCase))
                return NotFound("Vendedor inexistente.");

            var existingPhoto = await _db.Fotos.FirstOrDefaultAsync(
                existing => existing.VendedorId == foto.VendedorId);
            if (existingPhoto != null)
                return Conflict("Já existe uma foto na base de dados para o vendedor informado.");

            var fileData = new byte[checked((int)file.Length)];
            await using (var uploadStream = file.OpenReadStream())
            {
                await uploadStream.ReadExactlyAsync(fileData.AsMemory(), HttpContext.RequestAborted);
            }

            var newPhoto = new Foto
            {
                VendedorId = foto.VendedorId,
                ConteudoArquivo = fileData,
                NomeArquivo = Path.GetFileName(file.FileName),
                TipoArquivo = file.ContentType.ToLowerInvariant()
            };

            _db.Fotos.Add(newPhoto);
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            _logger.LogInformation("Foto enviada para o vendedor {VendedorId}.", foto.VendedorId);
            return Ok();
        }

        [HttpPut("{id}")]
        [RequestSizeLimit(5_500_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
        public async Task<IActionResult> Replace(long id, [FromForm] FotoVM foto)
        {
            if (id <= 0 || foto.VendedorId <= 0)
                return BadRequest("Foto ou vendedor inválido.");

            if (foto.File is not { Length: > 0 } file)
                return BadRequest("É necessário enviar um arquivo de imagem.");

            var validationError = await ValidateFileAsync(file);
            if (validationError != null)
                return validationError;

            var vendedor = await _db.Vendedores.FindAsync(foto.VendedorId);
            if (vendedor == null || !vendedor.Situacao.Equals("Ativo", StringComparison.OrdinalIgnoreCase))
                return NotFound("Vendedor inexistente.");

            var existingPhoto = await _db.Fotos.FirstOrDefaultAsync(
                existing => existing.Id == id && existing.VendedorId == foto.VendedorId,
                HttpContext.RequestAborted);
            if (existingPhoto == null)
                return NotFound("Foto inexistente para o vendedor informado.");

            var fileData = new byte[checked((int)file.Length)];
            await using (var uploadStream = file.OpenReadStream())
            {
                await uploadStream.ReadExactlyAsync(fileData.AsMemory(), HttpContext.RequestAborted);
            }

            existingPhoto.ConteudoArquivo = fileData;
            existingPhoto.NomeArquivo = Path.GetFileName(file.FileName);
            existingPhoto.TipoArquivo = file.ContentType.ToLowerInvariant();
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            _logger.LogInformation("Foto {FotoId} substituída para o vendedor {VendedorId}.", id, foto.VendedorId);
            return Ok();
        }

        private async Task<IActionResult?> ValidateFileAsync(IFormFile file)
        {
            const long maximumFileSize = 5 * 1024 * 1024;
            if (file.Length > maximumFileSize)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, "O arquivo não pode exceder 5 MiB.");

            if (string.IsNullOrWhiteSpace(file.ContentType))
                return BadRequest("O tipo de conteúdo da imagem é obrigatório.");

            var contentType = file.ContentType.ToLowerInvariant();
            if (contentType is not ("image/png" or "image/jpeg"))
                return BadRequest("Apenas arquivos PNG ou JPEG são permitidos.");

            var signatureLength = contentType == "image/png" ? 8 : 3;
            if (file.Length < signatureLength)
                return BadRequest("O conteúdo do arquivo não corresponde a uma imagem PNG ou JPEG válida.");

            var signature = new byte[signatureLength];
            await using var signatureStream = file.OpenReadStream();
            await signatureStream.ReadExactlyAsync(signature.AsMemory(), HttpContext.RequestAborted);
            return IsValidImageSignature(contentType, signature)
                ? null
                : BadRequest("O conteúdo do arquivo não corresponde a uma imagem PNG ou JPEG válida.");
        }

        private static bool IsValidImageSignature(string contentType, byte[] signature)
        {
            if (contentType == "image/png")
            {
                return signature[0] == 0x89
                    && signature[1] == 0x50
                    && signature[2] == 0x4E
                    && signature[3] == 0x47
                    && signature[4] == 0x0D
                    && signature[5] == 0x0A
                    && signature[6] == 0x1A
                    && signature[7] == 0x0A;
            }

            return contentType == "image/jpeg"
                && signature[0] == 0xFF
                && signature[1] == 0xD8
                && signature[2] == 0xFF;
        }
    }
}


