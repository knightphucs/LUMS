using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LUMS.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFavorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "YEU_THICH",
                columns: table => new
                {
                    MaYeuThich = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaDocGia = table.Column<int>(type: "int", nullable: false),
                    MaDauSach = table.Column<int>(type: "int", nullable: false),
                    NgayThem = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YEU_THICH", x => x.MaYeuThich);
                    table.ForeignKey(
                        name: "FK_YEU_THICH_DAU_SACH_MaDauSach",
                        column: x => x.MaDauSach,
                        principalTable: "DAU_SACH",
                        principalColumn: "MaDauSach",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YEU_THICH_TAI_KHOAN_MaDocGia",
                        column: x => x.MaDocGia,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_YEU_THICH_MaDauSach",
                table: "YEU_THICH",
                column: "MaDauSach");

            migrationBuilder.CreateIndex(
                name: "IX_YEU_THICH_MaDocGia_MaDauSach",
                table: "YEU_THICH",
                columns: new[] { "MaDocGia", "MaDauSach" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "YEU_THICH");
        }
    }
}
