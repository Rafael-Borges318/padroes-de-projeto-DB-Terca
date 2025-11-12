using System.Reflection.Metadata;
using System.Runtime.Intrinsics.Arm;
using Application.DTOs;
using Application.Interfaces;
using Application.Services;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

// >>> ADD: FluentValidation
using FluentValidation;
using FluentValidation.AspNetCore;
using Application.Validators;

var builder = WebApplication.CreateBuilder(args);

// OpenAPI/DB/Services
builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite("Data Source=app.db"));

builder.Services.AddScoped<IProdutoRepository, ProdutoRepository>();
builder.Services.AddScoped<IProdutoService, ProdutoService>();

// >>> ADD: FluentValidation (Minimal API)
// Registra descoberta automática dos validators no assembly
builder.Services.AddValidatorsFromAssemblyContaining<ProdutoCreateDtoValidator>();
// Habilita a integração com ASP.NET Core (útil p/ ModelState em controllers e utilidades comuns)
builder.Services.AddFluentValidationAutoValidation();

var app = builder.Build();

// Endpoints

// GET: listar todos
app.MapGet("/produtos", async (IProdutoService service, CancellationToken ct) =>
{
    var produtos = await service.ListarAsync(ct);
    return Results.Ok(produtos);
});

// GET: por id
app.MapGet("/produtos/{id}", async (int id, IProdutoService service, CancellationToken ct) =>
{
    var produto = await service.ObterAsync(id, ct);
    return produto != null ? Results.Ok(produto) : Results.NotFound();
});

// POST: criar produto (valida ProdutoCreateDto)
app.MapPost("/produtos", async (
    ProdutoCreateDto dto,
    IValidator<ProdutoCreateDto> validator,
    IProdutoService service,
    CancellationToken ct) =>
{
    var vr = await validator.ValidateAsync(dto, ct);
    if (!vr.IsValid)
        return Results.ValidationProblem(vr.ToDictionary());

    var produto = await service.CriarAsync(dto.Nome, dto.Descricao, dto.Preco, dto.Estoque, ct);
    return Results.Created($"/produtos/{produto.Id}", produto);
});

// PUT: atualização completa (usa DTO + validação completa)
app.MapPut("/produtos/{id}", async (
    int id,
    ProdutoUpdateDto dto,
    IValidator<ProdutoUpdateDto> validator,
    IProdutoService service,
    CancellationToken ct) =>
{
    var vr = await validator.ValidateAsync(dto, ct);
    if (!vr.IsValid)
        return Results.ValidationProblem(vr.ToDictionary());

    // Monte a entidade a partir do DTO (ou adapte seu service para aceitar DTO)
    var produtoAtualizado = await service.AtualizarAsync(id, new Produto
    {
        Nome = dto.Nome!,
        Descricao = dto.Descricao,
        Preco = dto.Preco!.Value,
        Estoque = dto.Estoque!.Value
    }, ct);

    return Results.Ok(produtoAtualizado);
});

// PATCH: atualização parcial (segue sua assinatura atual; valida manualmente apenas campos presentes se desejar)
app.MapPatch("/produtos/{id}", async (
    int id,
    Produto produto,
    IProdutoService service,
    CancellationToken ct) =>
{
    var produtoAtualizadoParcialmente = await service.AtualizarParcialAsync(id, produto, ct);
    return Results.Ok(produtoAtualizadoParcialmente);
});


app.MapDelete("/produtos/{id}", async (int id, IProdutoService service, CancellationToken ct) =>
{
    var removido = await service.RemoverAsync(id, ct);
    return removido ? Results.NoContent() : Results.NotFound();
});


if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.Run();