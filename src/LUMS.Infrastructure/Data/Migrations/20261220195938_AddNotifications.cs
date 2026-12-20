using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LUMS.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "THONG_BAO",
                columns: table => new
                {
                    MaThongBao = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaTaiKhoan = table.Column<int>(type: "int", nullable: false),
                    LoaiThongBao = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    NoiDung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    DuongDan = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: true),
                    NgayTao = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NgayDoc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    KhoaChongTrung = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_THONG_BAO", x => x.MaThongBao);
                    table.ForeignKey(
                        name: "FK_THONG_BAO_TAI_KHOAN_MaTaiKhoan",
                        column: x => x.MaTaiKhoan,
                        principalTable: "TAI_KHOAN",
                        principalColumn: "MaTaiKhoan",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_THONG_BAO_MaTaiKhoan_KhoaChongTrung",
                table: "THONG_BAO",
                columns: new[] { "MaTaiKhoan", "KhoaChongTrung" },
                unique: true,
                filter: "[KhoaChongTrung] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_THONG_BAO_MaTaiKhoan_NgayDoc_NgayTao",
                table: "THONG_BAO",
                columns: new[] { "MaTaiKhoan", "NgayDoc", "NgayTao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "THONG_BAO");
        }
    }
}
