using CodeQuest.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CodeQuest.Controllers;

/// <summary>Mapa do conhecimento, só leitura: quem registra é o Claude, pelo MCP.</summary>
[ApiController]
[Route("api/mapa")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class MapaController : ControllerBase
{
    private readonly IMapaService _mapa;

    public MapaController(IMapaService mapa) => _mapa = mapa;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ModuloDoMapa>>> Ver(CancellationToken ct) =>
        Ok((await _mapa.VerMapaAsync(ct: ct)).Valor);
}
