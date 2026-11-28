using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketingApi.Migrations
{
    /// <inheritdoc />
    public partial class AddAiFieldsToTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AiCategory",
                table: "Tickets",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiPriority",
                table: "Tickets",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiSuggestedSolution",
                table: "Tickets",
                type: "TEXT",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Tickets",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "AiCategory", "AiPriority", "AiSuggestedSolution" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "Tickets",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "AiCategory", "AiPriority", "AiSuggestedSolution" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "Tickets",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "AiCategory", "AiPriority", "AiSuggestedSolution" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$pnOHKR.N617N7e2SYZ.6UOkJMYtmt8OYWoNwzAvxdXAZLVEKRSW2G");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "PasswordHash",
                value: "$2a$11$7MU16KYoaME6vHsoDrp5q.xFpT/yHc4X5gA7VA5mmP9pX2l8L5UEe");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 3,
                column: "PasswordHash",
                value: "$2a$11$ROY2lHTYV3W3CBe.iFABsen1HslT2QWllR4pI1/FMofygFYFvYcGu");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiCategory",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "AiPriority",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "AiSuggestedSolution",
                table: "Tickets");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "PasswordHash",
                value: "$2a$11$PlcGmX0mYeEX1yU/gVdxCueS.zxI/GVjvbRXhqJR7zpgEEKuI54tO");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "PasswordHash",
                value: "$2a$11$Ru9NZ8ZyU2h9F3/euXJ0ve1hjh7lIlDK932o1WUkIH2G4qb/9gPYG");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 3,
                column: "PasswordHash",
                value: "$2a$11$tB24ROgFbFQ3ezh0eX8QOuR0TY3SKubo5JP5IVBqH6O48oXwOtIbW");
        }
    }
}
