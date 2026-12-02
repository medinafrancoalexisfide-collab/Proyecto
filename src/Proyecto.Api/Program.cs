var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Sirve el Angular compilado que está en wwwroot (index.html, .js, .css).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

// Una URL /api/... que no existe es un error de la API: 404, nunca la página de Angular.
app.Map("/api/{**resto}", () => Results.NotFound());

// Cualquier otra ruta (ej. /mis-turnos) la resuelve Angular en el navegador: devolvemos index.html.
app.MapFallbackToFile("index.html");

app.Run();
