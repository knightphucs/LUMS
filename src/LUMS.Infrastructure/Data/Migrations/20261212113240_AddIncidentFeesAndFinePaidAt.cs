using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LUMS.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIncidentFeesAndFinePaidAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NgayThanhToan",
                table: "PHIEU_PHAT",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PhiMatSach",
                table: "CAU_HINH_QUY_DINH",
                type: "decimal(12,0)",
                nullable: false,
                defaultValue: 200000m);

            migrationBuilder.AddColumn<decimal>(
                name: "PhiSachHong",
                table: "CAU_HINH_QUY_DINH",
                type: "decimal(12,0)",
                nullable: false,
                defaultValue: 50000m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NgayThanhToan",
                table: "PHIEU_PHAT");

            migrationBuilder.DropColumn(
                name: "PhiMatSach",
                table: "CAU_HINH_QUY_DINH");

            migrationBuilder.DropColumn(
                name: "PhiSachHong",
                table: "CAU_HINH_QUY_DINH");
        }
    }
}
