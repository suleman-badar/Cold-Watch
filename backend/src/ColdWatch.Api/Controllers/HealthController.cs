using System.Data.Common;
using ColdWatch.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ColdWatch.Api.Controllers;

[ApiController]
[Route("api/v1/health")]
public sealed class HealthController : ControllerBase
{
    private readonly IDbConnectionFactory _connectionFactory;

    public HealthController(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        using var connection = await _connectionFactory.CreateOpenConnectionAsync(ct);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";

        if (command is DbCommand dbCommand)
            await dbCommand.ExecuteScalarAsync(ct);
        else
            command.ExecuteScalar();

        return Ok(new { status = "ok", database = "connected" });
    }
}
