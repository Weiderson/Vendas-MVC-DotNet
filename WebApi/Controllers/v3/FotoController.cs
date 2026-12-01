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
    [ApiController]
    [Route("api/v{version:apiVersion}/foto")]
    [ApiVersion("3.0")]
    [SwaggerResponse(200, "OK", typeof(FotoVM))]
    public class FotoController : ControllerBase
    {
        private readonly Context _db;
        private readonly ILogger _logger;

        public FotoController(Context db, ILogger<FotoController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            try
            {
                _logger.Log(LogLevel.Information, "Buscando registros.");

                var _fotos = await _db.Fotos.ToListAsync();

                if (!_fotos.Any())
                    return NotFound("Lista de fotos nula ou vazia.");

                _logger.Log(LogLevel.Information, "Registros retornados.");

                return Ok(_fotos);
            }
            catch (Exception ex)
            {
                _logger.Log(LogLevel.Error, "Ocorreu um erro na requisição: " + ex.Message);
                return NotFound();
            }
        }


        [HttpGet]
        [Route("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            try
            {
                _logger.Log(LogLevel.Information, "Buscando registros.");

                var _foto = await _db.Fotos.FirstOrDefaultAsync(f => f.VendedorId == id);

                if (_foto == null)
                    return NotFound("Lista de fotos nula ou vazia.");

                _logger.Log(LogLevel.Information, "Registros retornados.");

                return Ok(_foto);
            }
            catch (Exception ex)
            {
                _logger.Log(LogLevel.Error, "Ocorreu um erro na requisição: " + ex.Message);
                return NotFound();
            }
        }


        [HttpDelete]
        [Authorize]
        [Route("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            try
            {
                _logger.Log(LogLevel.Information, "Excluindo registro - físico.");

                var _foto = await _db.Fotos.FindAsync(id);

                if (_foto == null)
                    return NotFound("Foto inexistente.");

                //_db.Fotos.RemoveRange(_db.Fotos.Where(f => f.VendedorId == _foto.VendedorId));

                _db.Fotos.Remove(_foto);
                await _db.SaveChangesAsync();

                _logger.Log(LogLevel.Information, "Registro excluído - físico.");
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.Log(LogLevel.Error, "Ocorreu um erro na requisição: " + ex.Message);
                return NotFound();
            }
        }


        [HttpPost]
        [Authorize]
        [Route("Upload")]
        [RequestSizeLimit(5_500_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
        public async Task<IActionResult> Upload([FromForm] FotoVM foto)
        {
            const long maximumFileSize = 5 * 1024 * 1024;
            var file = foto.File;

            if (foto.VendedorId <= 0)
                return BadRequest("VendedorId inválido.");

            if (file == null || file.Length == 0)
                return BadRequest("É necessário enviar um arquivo de imagem.");

            if (file.Length > maximumFileSize)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, "O arquivo não pode exceder 5 MiB.");

            if (string.IsNullOrWhiteSpace(file.ContentType))
                return BadRequest("O tipo de conteúdo da imagem é obrigatório.");

            var declaredContentType = file.ContentType.ToLowerInvariant();
            if (declaredContentType is not ("image/png" or "image/jpeg"))
                return BadRequest("Apenas arquivos PNG ou JPEG são permitidos.");

            var signatureLength = declaredContentType == "image/png" ? 8 : 3;
            if (file.Length < signatureLength)
                return BadRequest("O conteúdo do arquivo não corresponde a uma imagem PNG ou JPEG válida.");

            var signature = new byte[signatureLength];
            await using (var signatureStream = file.OpenReadStream())
            {
                await signatureStream.ReadExactlyAsync(signature.AsMemory(), HttpContext.RequestAborted);
                if (!IsValidImageSignature(declaredContentType, signature))
                    return BadRequest("O conteúdo do arquivo não corresponde a uma imagem PNG ou JPEG válida.");
            }

            var vendedor = await _db.Vendedores.FindAsync(foto.VendedorId);
            if (vendedor == null || vendedor.DtExclusao != null)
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
                TipoArquivo = declaredContentType
            };

            _db.Fotos.Add(newPhoto);
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            _logger.LogInformation("Foto enviada para o vendedor {VendedorId}.", foto.VendedorId);
            return Ok();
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


