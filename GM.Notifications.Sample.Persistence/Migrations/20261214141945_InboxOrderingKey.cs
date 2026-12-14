using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GM.Notifications.Sample.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InboxOrderingKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ordering_key",
                schema: "messaging",
                table: "inbox_messages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_inbox_messages_ordering",
                schema: "messaging",
                table: "inbox_messages",
                columns: new[] { "consumer_name", "ordering_key", "received_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inbox_messages_ordering",
                schema: "messaging",
                table: "inbox_messages");

            migrationBuilder.DropColumn(
                name: "ordering_key",
                schema: "messaging",
                table: "inbox_messages");
        }
    }
}
