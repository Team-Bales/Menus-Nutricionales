namespace Menus.Api.Controladores;

/// <summary>Cuerpo de <c>POST /api/comunicados</c> y <c>PUT /api/comunicados/{id}</c>.</summary>
/// <param name="Titulo">Título.</param>
/// <param name="Texto">Cuerpo del comunicado.</param>
/// <param name="Destinatario">«Todos», «Personal» o «Pacientes».</param>
public sealed record CuerpoDeComunicado(string Titulo, string Texto, string Destinatario);
