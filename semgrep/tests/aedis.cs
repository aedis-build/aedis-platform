using System.Net.Http;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

public class BadHost : AedisApiHost
{
    // ruleid: aedis.enable-authentication-false
    protected override bool EnableAuthentication => false;
    // ruleid: aedis.swagger-enabled-unconditionally
    protected override bool EnableSwagger => true;
}

public class GoodHost : AedisApiHost
{
    // ok: aedis.enable-authentication-false
    protected override bool EnableAuthentication => true;
    // ok: aedis.swagger-enabled-unconditionally
    protected override bool EnableSwagger => Environment.IsDevelopment();
    // ok: aedis.swagger-enabled-unconditionally
    // protected override bool EnableSwagger => true;
}

public class OrdersController : ControllerBase
{
    // ruleid: aedis.allow-anonymous-on-write-verb
    [AllowAnonymous]
    [HttpPost("orders")]
    public IActionResult Create() { return Ok(); }

    // ruleid: aedis.allow-anonymous-on-write-verb
    [HttpDelete]
    [AllowAnonymous]
    public IActionResult Remove() { return Ok(); }

    // ok: aedis.allow-anonymous-on-write-verb
    [AllowAnonymous]
    [HttpGet("orders")]
    public IActionResult List() { return Ok(); }

    // ok: aedis.allow-anonymous-on-write-verb
    [Authorize]
    [HttpPost("orders/approve")]
    public IActionResult Approve() { return Ok(); }
}

public class Repo
{
    public void Queries(System.Data.IDbConnection conn, string id, string name)
    {
        // ruleid: aedis.dapper-sql-interpolation
        conn.Query<int>($"select * from orders where id = {id}");
        // ruleid: aedis.dapper-sql-interpolation
        conn.ExecuteAsync("delete from orders where name = '" + name + "'");
        // ok: aedis.dapper-sql-interpolation
        conn.Query<int>("select * from orders where id = @id", new { id });
        // ok: aedis.dapper-sql-interpolation
        conn.Execute("update orders set x = @x", new { x = name });
    }

    public void Tls(HttpClientHandler handler)
    {
        // ruleid: aedis.tls-validation-disabled
        handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => true;
        // ruleid: aedis.tls-validation-disabled
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        // ok: aedis.tls-validation-disabled
        handler.ServerCertificateCustomValidationCallback = (m, c, ch, e) => e == System.Net.Security.SslPolicyErrors.None;
    }

    public void Deserialize(byte[] data)
    {
        // ruleid: aedis.insecure-deserialization
        var f = new BinaryFormatter();
        // ruleid: aedis.insecure-deserialization
        var s = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.All };
        // ok: aedis.insecure-deserialization
        var t = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None };
    }

    public void Logs(ILogger log, string password, string apiKey, string orderId, Options o)
    {
        // ruleid: aedis.sensitive-data-in-log
        log.LogInformation("login {Password}", password);
        // ruleid: aedis.sensitive-data-in-log
        log.LogDebug("key {Key}", o.ApiKey);
        // ok: aedis.sensitive-data-in-log
        log.LogInformation("order {OrderId}", orderId);
    }

    public void Cors(CorsPolicyBuilder b)
    {
        // ruleid: aedis.cors-any-origin-with-credentials
        b.AllowAnyOrigin().AllowAnyHeader().AllowCredentials();
        // ok: aedis.cors-any-origin-with-credentials
        b.WithOrigins("https://app.example.com").AllowCredentials();
    }

    public IActionResult Redirects(string returnUrl, HttpContext ctx)
    {
        // ruleid: aedis.open-redirect
        ctx.Response.Redirect(returnUrl);
        // ok: aedis.open-redirect
        ctx.Response.Redirect("/home");
        if (Url.IsLocalUrl(returnUrl))
        {
            // ok: aedis.open-redirect
            return Redirect(returnUrl);
        }
        // ok: aedis.open-redirect
        return LocalRedirect(returnUrl);
    }

    public IActionResult RedirectAway(string next)
    {
        // ruleid: aedis.open-redirect
        return Redirect(next);
    }

    public void Cookies(HttpResponse r)
    {
        // ruleid: aedis.cookie-missing-flags
        r.Cookies.Append("sid", "v", new CookieOptions { HttpOnly = true });
        // ruleid: aedis.cookie-missing-flags
        var plain = new CookieOptions();
        // ok: aedis.cookie-missing-flags
        r.Cookies.Append("sid", "v", new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict });
        // ok: aedis.cookie-missing-flags
        var lax = new CookieOptions { SameSite = SameSiteMode.Lax, HttpOnly = true, Secure = true, Path = "/" };
    }

    public void Jwt(JwtBearerOptions o)
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            // ruleid: aedis.jwt-validation-disabled
            ValidateAudience = false,
            // ruleid: aedis.jwt-validation-disabled
            RequireSignedTokens = false,
            // ok: aedis.jwt-validation-disabled
            ValidateIssuer = true,
        };
    }

    public void ErrorPages(WebApplication app, IWebHostEnvironment env)
    {
        // ruleid: aedis.developer-exception-page
        app.UseDeveloperExceptionPage();
        if (env.IsDevelopment())
        {
            // ok: aedis.developer-exception-page
            app.UseDeveloperExceptionPage();
        }
    }
}

public class FilesController : ControllerBase
{
    private const string Root = "/var/data/uploads";

    public IActionResult Run([FromQuery] string tool, [FromHeader(Name = "X-Args")] string args, IFormFile upload, Attachment doc)
    {
        // ruleid: aedis.process-start-tainted
        Process.Start(tool);
        // ruleid: aedis.process-start-tainted
        System.Diagnostics.Process.Start(tool);
        // ruleid: aedis.process-start-tainted
        var direct = new ProcessStartInfo("convert", Request.Query["args"]);
        // ruleid: aedis.process-start-tainted
        ProcessStartInfo typed = new("convert", upload.FileName);
        var info = new ProcessStartInfo("convert");
        // ruleid: aedis.process-start-tainted
        info.Arguments = args;
        // ruleid: aedis.process-start-tainted
        var shell = new ProcessStartInfo { FileName = tool, UseShellExecute = false };
        // ruleid: aedis.process-start-tainted
        var withArgs = new ProcessStartInfo("sh") { Arguments = "-c " + args };
        // ruleid: aedis.process-start-tainted
        ProcessStartInfo target = new() { FileName = tool };
        // ruleid: aedis.process-start-tainted
        var process = new Process { StartInfo = { FileName = tool } };
        // ruleid: aedis.process-start-tainted
        process.StartInfo.Arguments = args;
        // ruleid: aedis.process-start-tainted
        var watched = new Process { StartInfo = { FileName = "sh", Arguments = args }, EnableRaisingEvents = true };
        // ruleid: aedis.process-start-tainted
        var nested = new System.Diagnostics.Process { StartInfo = new() { FileName = tool } };
        var qualifiedInfo = new System.Diagnostics.ProcessStartInfo("sh");
        // ruleid: aedis.process-start-tainted
        qualifiedInfo.Arguments = args;
        // ruleid: aedis.process-start-tainted
        System.Diagnostics.ProcessStartInfo qualifiedTarget = new() { FileName = tool };
        // ok: aedis.process-start-tainted
        info.WorkingDirectory = "/var/data";
        // ruleid: aedis.process-start-tainted
        Process.Start("sh", $"-c {args}");
        // ok: aedis.process-start-tainted
        Process.Start("convert", "--version");
        // ok: aedis.process-start-tainted
        info.Arguments = "--strip";
        // ok: aedis.process-start-tainted
        doc.FileName = upload.FileName;
        tool = "convert";
        // ok: aedis.process-start-tainted
        Process.Start(tool);
        return Ok();
    }

    public static IResult RunMinimal(HttpRequest req, [FromBody] RunRequest body)
    {
        // ruleid: aedis.process-start-tainted
        Process.Start(req.Form["tool"]);
        // ruleid: aedis.process-start-tainted
        Process.Start(body.Tool);
        return Results.Ok();
    }

    public static void Map(WebApplication app)
    {
        // ruleid: aedis.process-start-tainted
        app.MapGet("/run", ([FromQuery] string tool) => Process.Start(tool));
        app.MapPost("/read", async ([FromBody] RunRequest body, int page) =>
        {
            // ruleid: aedis.path-traversal
            return await System.IO.File.ReadAllTextAsync(body.Tool);
        });
    }

    public IActionResult Download([FromRoute] string name, [FromBody] Note note, IFormFile upload, HttpContext ctx)
    {
        // ruleid: aedis.path-traversal
        var raw = Path.Combine(Root, name);
        // ruleid: aedis.path-traversal
        var qualified = System.IO.Path.Combine(Root, name);
        // ruleid: aedis.path-traversal
        using var stream = new FileStream(upload.FileName, FileMode.Create);
        // ruleid: aedis.path-traversal
        var size = new FileInfo(name).Length;
        // ruleid: aedis.path-traversal
        var text = System.IO.File.ReadAllText(ctx.Request.Query["file"]);
        // ruleid: aedis.path-traversal
        System.IO.File.Copy("/var/data/template.txt", name);
        // ruleid: aedis.path-traversal
        var unchecked1 = System.IO.File.ReadAllBytes(Path.GetFullPath(Path.Combine(Root, name)));

        // ok: aedis.path-traversal
        System.IO.File.WriteAllText("/var/data/notes.txt", note.Text);
        // ok: aedis.path-traversal
        var safe = Path.Combine(Root, Path.GetFileName(name));
        // ok: aedis.path-traversal
        var full = Path.GetFullPath(Path.Combine(Root, name));
        // ruleid: aedis.path-traversal
        System.IO.File.Delete(full);
        if (full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ruleid: aedis.path-traversal
            System.IO.File.Delete(name);
            // ok: aedis.path-traversal
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            // ok: aedis.path-traversal
            System.IO.File.Move(full, full + ".bak");
            // ok: aedis.path-traversal
            System.IO.File.WriteAllText(Path.Combine(full, "meta.txt"), "x");
            // ok: aedis.path-traversal
            return File(System.IO.File.ReadAllBytes(full), "application/octet-stream");
        }
        if (Path.GetFullPath(name).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ok: aedis.path-traversal
            Directory.CreateDirectory(name);
        }
        string resolved = Path.GetFullPath(Path.Combine(Root, name));
        if (resolved.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ok: aedis.path-traversal
            System.IO.File.Delete(resolved);
        }
        if (!resolved.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ruleid: aedis.path-traversal
            System.IO.File.Delete(resolved);
        }
        if (resolved.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal) == false)
        {
            // ruleid: aedis.path-traversal
            System.IO.File.Delete(resolved);
        }
        if (name.Length > 3 && !resolved.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ruleid: aedis.path-traversal
            System.IO.File.Delete(resolved);
        }
        // ok: aedis.path-traversal
        if (Path.GetFullPath(Path.Combine(Root, name)).StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ruleid: aedis.path-traversal
            var fromQuery = System.IO.File.ReadAllText(Request.Query["other"]);
        }
        // ruleid: aedis.path-traversal
        Directory.Delete(resolved, true);
        if (name.StartsWith("docs/", StringComparison.Ordinal))
        {
            // ruleid: aedis.path-traversal
            System.IO.File.Delete(name);
        }
        name = Path.GetFileName(name);
        // ok: aedis.path-traversal
        var renamed = Path.Combine(Root, name);
        // ok: aedis.path-traversal
        var fixedPath = Path.Combine(Root, "readme.txt");
        return NotFound();
    }

    public void Unzip(ZipArchive archive, string dest, Tenant tenant)
    {
        foreach (var entry in archive.Entries)
        {
            var target = Path.Combine(dest, entry.FullName);
            // ruleid: aedis.zip-slip
            entry.ExtractToFile(target, true);
            // ruleid: aedis.zip-slip
            System.IO.File.WriteAllBytes(target, Array.Empty<byte>());
            // ok: aedis.zip-slip
            var exists = System.IO.File.Exists(target);
        }
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            // ruleid: aedis.zip-slip
            entry.ExtractToFile(Path.Combine(dest, entry.FullName));
            // ruleid: aedis.zip-slip
            using var created = System.IO.File.Create(Path.Combine(dest, entry.FullName));
            // ruleid: aedis.zip-slip
            using var inline = new FileStream(Path.Combine(dest, entry.Name), FileMode.Create);
        }
        foreach (var entry in archive.Entries)
        {
            var target = Path.GetFullPath(Path.Combine(dest, entry.FullName));
            if (target.StartsWith(dest + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                // ok: aedis.zip-slip
                entry.ExtractToFile(target, true);
            }
            if (!target.StartsWith(dest + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                // ruleid: aedis.zip-slip
                entry.ExtractToFile(target, true);
            }
        }
        foreach (var entry in archive.Entries)
        {
            string loose = Path.GetFullPath(Path.Combine(dest, entry.Name));
            // ruleid: aedis.zip-slip
            using var output = new FileStream(loose, FileMode.Create);
            var joined = Path.Combine(dest, entry.FullName);
            if (joined.StartsWith(dest, StringComparison.Ordinal))
            {
                // ruleid: aedis.zip-slip
                entry.ExtractToFile(joined);
            }
            if (Path.GetFullPath(joined).StartsWith(dest + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                // ok: aedis.zip-slip
                entry.ExtractToFile(joined);
            }
        }
        foreach (var entry in archive.Entries.Where(e => e.Length > 0))
        {
            // ruleid: aedis.zip-slip
            entry.ExtractToFile(Path.Combine(dest, entry.FullName));
            // ruleid: aedis.zip-slip
            using var filtered = System.IO.File.OpenWrite(Path.Combine(dest, entry.FullName));
        }
        var single = archive.GetEntry("readme.txt");
        // ruleid: aedis.zip-slip
        single.ExtractToFile(Path.Combine(dest, single.FullName));
        var report = Path.Combine(dest, tenant.Name);
        // ok: aedis.zip-slip
        System.IO.File.WriteAllText(report, "done");
        // ok: aedis.zip-slip
        ZipFile.ExtractToDirectory("in.zip", dest);
    }

    public async Task UnzipOne(ZipArchiveEntry entry, string dest)
    {
        // ruleid: aedis.zip-slip
        await entry.ExtractToFileAsync(Path.Combine(dest, entry.FullName));
        var target = Path.Combine(dest, entry.FullName);
        // ruleid: aedis.zip-slip
        using var one = System.IO.File.Create(target);
        var full = Path.GetFullPath(Path.Combine(dest, entry.FullName));
        if (full.StartsWith(dest + Path.DirectorySeparatorChar, StringComparison.Ordinal) == false)
        {
            // ruleid: aedis.zip-slip
            await entry.ExtractToFileAsync(full);
        }
        if (full.StartsWith(dest + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            // ok: aedis.zip-slip
            await entry.ExtractToFileAsync(full);
        }
    }

    public void Xml(Stream input)
    {
        // ruleid: aedis.xxe
        var parse = new XmlReaderSettings { DtdProcessing = DtdProcessing.Parse };
        // ruleid: aedis.xxe
        var qualified = new XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Parse };
        var doc = new XmlDocument();
        // ruleid: aedis.xxe
        doc.XmlResolver = new XmlUrlResolver();
        // ruleid: aedis.xxe
        var legacy = new XmlReaderSettings { ProhibitDtd = false };
        // ok: aedis.xxe
        var prohibit = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        // ok: aedis.xxe
        // settings.DtdProcessing = DtdProcessing.Parse;
        // ok: aedis.xxe
        doc.XmlResolver = null;
    }
}
