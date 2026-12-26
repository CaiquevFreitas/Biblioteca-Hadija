using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BibliotecaHadija.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LibraryDbContext))]
[Migration("20261226190000_AddDefaultGenres")]
public sealed class AddDefaultGenres : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO Genres (Name, NormalizedName) VALUES
                ('Autoajuda e Desenvolvimento', 'AUTOAJUDA E DESENVOLVIMENTO'),
                ('Autobiografia', 'AUTOBIOGRAFIA'),
                ('Aventura', 'AVENTURA'),
                ('Biografia', 'BIOGRAFIA'),
                ('Drama', 'DRAMA'),
                ('Fantasia', 'FANTASIA'),
                ('Ficção', 'FICCAO'),
                ('Ficção Científica', 'FICCAO CIENTIFICA'),
                ('Horror', 'HORROR'),
                ('Infantil', 'INFANTIL'),
                ('Infantojuvenil', 'INFANTOJUVENIL'),
                ('Mistério', 'MISTERIO'),
                ('Policial', 'POLICIAL'),
                ('Romance', 'ROMANCE'),
                ('Suspense', 'SUSPENSE'),
                ('Técnico, didático ou acadêmico', 'TECNICO, DIDATICO OU ACADEMICO'),
                ('Terror', 'TERROR'),
                ('Tragédia', 'TRAGEDIA')
            ON CONFLICT (NormalizedName) DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Os gêneros podem ser preexistentes ou já estar vinculados a livros.
        // O esquema anterior aceita esses registros sem alteração.
    }
}
