using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Discount.Grpc.Migrations
{
    /// <inheritdoc />
    public partial class AddTaxRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaxRates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Country = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Rate = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxRates", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "TaxRates",
                columns: new[] { "Id", "Country", "Name", "Rate", "State" },
                values: new object[,]
                {
                    { 1, "United States", "CA sales tax", 0.0725m, "California" },
                    { 2, "United States", "NY sales tax", 0.04m, "New York" },
                    { 3, "United States", "TX sales tax", 0.0625m, "Texas" },
                    { 4, "Canada", "GST", 0.05m, null },
                    { 5, "UK", "VAT", 0.20m, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_Country_State",
                table: "TaxRates",
                columns: new[] { "Country", "State" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaxRates");
        }
    }
}
