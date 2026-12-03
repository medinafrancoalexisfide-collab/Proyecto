using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Proyecto.Api.Data.Migraciones
{
    /// <inheritdoc />
    public partial class CuitOpcional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_Cuit",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Cuit",
                table: "AspNetUsers",
                type: "nchar(11)",
                fixedLength: true,
                maxLength: 11,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nchar(11)",
                oldFixedLength: true,
                oldMaxLength: 11);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Cuit",
                table: "AspNetUsers",
                column: "Cuit",
                unique: true,
                filter: "[Cuit] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_Cuit",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<string>(
                name: "Cuit",
                table: "AspNetUsers",
                type: "nchar(11)",
                fixedLength: true,
                maxLength: 11,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nchar(11)",
                oldFixedLength: true,
                oldMaxLength: 11,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Cuit",
                table: "AspNetUsers",
                column: "Cuit",
                unique: true);
        }
    }
}
