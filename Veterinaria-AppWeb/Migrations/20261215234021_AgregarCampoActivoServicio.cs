using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Veterinaria_AppWeb.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCampoActivoServicio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "Servicio",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Activo",
                table: "Servicio");
        }
    }
}
