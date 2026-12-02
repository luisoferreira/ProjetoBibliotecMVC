
using System.Runtime.CompilerServices;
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
        ;// valida campos especificos de administrador
        if (model.TipoUsuario == "Administrador")
        {
            //valida se o campo esta vazio ou esta em branco
            if (string.IsNullOrWhiteSpace(model.NIF))
            {
                ModelState.AddModelError("NIF", "Informe o NIF do administrador.");
            }
            else
            {
                //verifica se o NIF ja esta cadastrado no banco de dados
                bool nifExiste = await _context.Administrador.AnyAsync(a => a.NIF == model.NIF);
                if (nifExiste)
                {
                    ModelState.AddModelError("NIF", "Este NIF já está cadastrado.");
                }
            }
        }
        //Verifica a extensão da imagem
        if (model.Foto != null)
        {
            //obtem a extensão do arquivo e converte para letras minusculas
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            string[] extensoesPermitidas = { ".jpg", ".jpeg", ".png", ".webp" };
            // verifica se a extensão do arquivo não está na lista de extensões permitidas
            // Contains(extensao) -> verifica se detereminado valor está dentro do array e retorna true ou false
            if (!extensoesPermitidas.Contains(extensao))
            {
                ModelState.AddModelError("Foto", "Formato de imagem inválido.");
            }
        }

        // Verifica se existem erros de validação
        if (!ModelState.IsValid)
        {
            // temos que carregar os cursos novamente, pois o viewbag não mantem os dados entre as requisições
            // para preencher o select novamente, precisamos carregar os cursos novamente, ai nos chamamos o CarregarCursos()
            await CarregarCursos();
            return View(model);
        }

        Usuario usuario = new Usuario
        {
            Nome = model.Nome,
            Email = model.Email,
            DataCadastro = DateTime.Now,
            Excluido = false
        };

        //gera o hash da senha
        usuario.Senha = _passwordHasher.HashPassword(usuario, model.Senha);
        if (model.Foto != null)
        {
            //Define a pasta onde as fotos serão armazanadas 
            // _environment.WebRootPath: retorna o caminho físico da pasta wwwroot 
            // Path.Combine: combina as partes do caminho , utilizando separadores do sistema operacional 
            // "imgs" e "usuarios" são subpastas onde as imagens serão armazenadas.
            // wwwroot/imgs/usuarios
            var pasta = Path.Combine(_environment.WebRootPath, "imgs", "usuarios");

            //Cria a pasta caso ela não exista
            Directory.CreateDirectory(pasta);

            // Obtém a extensão da imagem (que já validamos antes)
            var extensao = Path.GetExtension(model.Foto.FileName).ToLower();

            // "ex: 123456.png"
            //guid gera um numero aleatorio que nao se repete
            var nomeArquivo = Guid.NewGuid().ToString() + extensao;

            // Monta o caminho completo do arquivo
            var caminho = Path.Combine(pasta, nomeArquivo);

            //Salva a imagem
            // FileStream():Classe utilizada para realizar operações  leitura e escrita em arquivos
            // FileMode.Create: Cria um novo arquivo ou sobreescreve um arquivo existente 
            using (var stream = new FileStream(caminho, FileMode.Create))
            {
                // CopyToAsync(): Copia o conteúdo da foto que o usuário enviou (model.foto) enviando para o arquivo 
                await model.Foto.CopyToAsync(stream);
            }
            // Define o caminho da foto no banco de dados 
            usuario.CaminhoFoto = "/imgs/usuarios/" + nomeArquivo;
            Console.WriteLine(usuario.CaminhoFoto);

        }
        //Adiciona o usuario ao contexto
        _context.Usuario.Add(usuario);
        //cria o registro especifico do aluno 
        if (model.TipoUsuario == "Aluno")
        {
            Aluno aluno = new Aluno
            {
                IdAlunoNavigation = usuario,
                Matricula = model.Matricula!,
                Celular = model.Celular,
                DataNascimento = model.DataNascimento!.Value,
                IdCurso = model.IdCurso!.Value,
                EmailVerificado = false,
            };
            _context.Aluno.Add(aluno);
        }

        if (model.TipoUsuario == "Administrador")
        {
            Administrador administrador = new Administrador
            {
                IdAdministradorNavigation = usuario,
                NIF = model.NIF!,
                NivelAcesso = 1
            };

            _context.Administrador.Add(administrador);

        }

        //Salva o usuário e seu respectivo perfil(adm ou aluno)
        await _context.SaveChangesAsync();

        // Armazena uma mensagem temporária de sucesso
        // podemos estilizar depois 
        TempData["Sucesso"] = "Usuário cadastrado com sucesso!";


    return RedirectToAction("Index");
    }

        [HttpGet]
        public async Task<IActionResult> Index(string? busca, int? IdCurso, string? tipoUsuario, bool? excluido)
        {
        // Cria a consulta dos usuários e seus relacionamentos (JOIN)
        var consulta = _context.Usuario.Include
        // Carrega os dados do aluno e dos cursos associados a ele 
        // Include: Carrega um relacionamento direto da entidade principal(Usuario)
        (u => u.Aluno)
        //ThenInclude carrega um relacionamento direto da entidade incluida anteriormente (Aluno)
            .ThenInclude(a => a!.IdCursoNavigation)  
            //ASQueryable(): permite construir a consulta antes de executa-la
            // possibilita adicionar filtros, ordenações e outras condições antes da nusca no banco de dados
        .AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            consulta = consulta.Where(u => 
             u.Nome.Contains(busca) ||
             u.Email.Contains(busca) ||
              (u.Aluno != null && u.Aluno.IdCursoNavigation.Nome.Contains(busca))
            );
            
        }

        // Filtra pelo curso selecionado
        if (IdCurso.HasValue)
        {
            consulta = consulta.Where(u => 
            u.Aluno != null &&
            u.Aluno.IdCurso == IdCurso.Value
            ); 
        }

        //filtra pelo tipo de usuario 
        if(tipoUsuario == "Aluno")
        {
            consulta =consulta.Where( u => u.Aluno != null );
        }
        else if(tipoUsuario == "Administrador")
        {
            consulta =consulta.Where(u => u.Administrador != null);
        }

        // Filtra pelo status do usuario 
        if (excluido.HasValue)
        {
                consulta =consulta.Where( u=> u.Excluido == excluido.Value);
        }

        // Carrega os cursos disponiveis para o filtro 
        await CarregarCursos();

        // Mantem os valores preeenchidos nos campos de busca e filtros
        ViewBag.Busca = busca;
        ViewBag.IdCurso = IdCurso;
        ViewBag.TipoUsuario = tipoUsuario;
        ViewBag.Excluido = excluido;

        // Executa a consulta e ordena os usuarios pelo nome 
        var usuarios = await consulta
        .OrderBy(u => u.Nome)
        .ToListAsync();

        //Retorna a visualização da index(listagem de usuários), com os usuarios encontrados( com filtro ou não).
        return View(usuarios);
        

    }
}



