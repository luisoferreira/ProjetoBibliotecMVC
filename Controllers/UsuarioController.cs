
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Projeto_Bibliotec_MVC.Data;
using Projeto_Bibliotec_MVC.Models;

namespace Projeto_Bibliotec_MVC.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuarioController : Controller
{
    private readonly AppDbContext _context;

    // Permite acessar informações do ambiente da aplicação, como o caminho da pasta wwwroot.
    private readonly IWebHostEnvironment _environment;
    private readonly IPasswordHasher<Usuario> _passwordHasher;

    public UsuarioController(AppDbContext context, IWebHostEnvironment environment, IPasswordHasher<Usuario> passwordHasher)
    {
        _context = context;
        _environment = environment;
        _passwordHasher = passwordHasher;
    }

    //carrega os cursos cadastrados no banco de dados
    // ViewBag -> utiliza tipagem dinamica, permitindo criar e acessar as propriedades sem precisar realizar uma conversão
    private async Task CarregarCursos()
    {
        ViewBag.Cursos = await _context.Curso
             .OrderBy(c => c.Nome)
             .ToListAsync();
    }

    [HttpGet]
    public async Task<IActionResult> Cadastrar()
    {
        await CarregarCursos();

        //retorna a view com uma viewmodel vazia
        // por boas praticas, é legal retornar a view model para garantir que o model seja inicializado
        // instanciando o objeto CadastrarUsuarioViewModel
        return View(new CadastrarUsuarioViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Cadastrar(CadastrarUsuarioViewModel model)
    {
        if (model.TipoUsuario != "Aluno" && model.TipoUsuario != "Administrador")
        {
            ModelState.AddModelError("TipoUsuario", "Tipo de usuário inválido.");
        }

        bool emailExiste = await _context.Usuario.AnyAsync(u => u.Email == model.Email && u.Excluido == false);
        if (emailExiste)
        {
            ModelState.AddModelError("Email", "O e-mail informado já está cadastrado.");
        }

        // valida campos especificos de aluno
        if (model.TipoUsuario == "Aluno")
        {
            //valida se o campo esta vazio ou esta em branco
            if (string.IsNullOrWhiteSpace(model.Matricula))
            {
                ModelState.AddModelError("Matricula", "Informe a matrícula.");
            }
            else
            {
                //verifica se a matricula ja esta cadastrada no banco de dados
                bool matriculaExiste = await _context.Aluno.AnyAsync(a => a.Matricula == model.Matricula);
                if (matriculaExiste)
                {
                    ModelState.AddModelError("Matricula", "A matrícula informada já está cadastrada.");
                }
            }

            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF do aluno.");
            }

            if (!model.DataNascimento.HasValue)
            {
                ModelState.AddModelError("DataNascimento", "Informe a data de nascimento.");
            }
            else if (model.DataNascimento.Value >= DateOnly.FromDateTime(DateTime.Today))
            {
                ModelState.AddModelError("DataNascimento", "Data de nasciment inválida.");
            }

            bool cursoExiste = await _context.Curso.AnyAsync(c => c.IdCurso == model.IdCurso);
            if (!cursoExiste)
            {
                ModelState.AddModelError("IdCurso", "Selecione um curso válido.");
            }
        }
    }

}

