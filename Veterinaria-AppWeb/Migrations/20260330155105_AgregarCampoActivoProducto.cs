using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Veterinaria_AppWeb.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCampoActivoProducto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "Productos",
                type: "bit",
                nullable: false,
                // true: los productos que ya existen al aplicarla quedan activos.
                // Antes era false, y en las bases donde ya se aplicó así todos quedaron inactivos.
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Activo",
                table: "Productos");
        }
    }
}
