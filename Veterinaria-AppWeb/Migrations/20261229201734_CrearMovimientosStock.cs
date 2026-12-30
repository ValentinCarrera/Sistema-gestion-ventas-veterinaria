using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Veterinaria_AppWeb.Migrations
{
    /// <inheritdoc />
    public partial class CrearMovimientosStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MovimientosStock",
                columns: table => new
                {
                    Id_MovimientoStock = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Id_Producto = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    StockResultante = table.Column<int>(type: "int", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReferenciaTipo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ReferenciaId = table.Column<int>(type: "int", nullable: true),
                    UsuarioId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosStock", x => x.Id_MovimientoStock);
                    table.ForeignKey(
                        name: "FK_MovimientosStock_Productos_Id_Producto",
                        column: x => x.Id_Producto,
                        principalTable: "Productos",
                        principalColumn: "Id_Producto",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosStock_Id_Producto_Fecha",
                table: "MovimientosStock",
                columns: new[] { "Id_Producto", "Fecha" });

            // Punto de partida del historial: un movimiento Inicial (Tipo = 0) por cada producto
            // con stock, activo o inactivo
            migrationBuilder.Sql(@"
INSERT INTO [MovimientosStock]
    ([Id_Producto], [Fecha], [Tipo], [Cantidad], [StockResultante], [Motivo],
     [ReferenciaTipo], [ReferenciaId], [UsuarioId], [UsuarioNombre])
SELECT [Id_Producto], GETDATE(), 0, [Stock], [Stock], N'Stock inicial',
       NULL, NULL, NULL, N'Sistema'
FROM [Productos]
WHERE [Stock] > 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimientosStock");
        }
    }
}
