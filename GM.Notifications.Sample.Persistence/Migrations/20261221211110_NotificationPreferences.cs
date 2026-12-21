using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GM.Notifications.Sample.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotificationPreferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // WhatsApp messages are now pre-approved templates. A free-text row still waiting to go out cannot be
            // turned into one, so it is cancelled (status 4) rather than sent with an empty template.
            migrationBuilder.Sql(
                """UPDATE whatsapp."WhatsAppNotifications" SET status = 4, failure_reason = 'Cancelled by the template migration.' WHERE status = 1;""");

            migrationBuilder.DropColumn(
                name: "body",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.EnsureSchema(
                name: "preferences");

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "language_code",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<List<string>>(
                name: "parameters",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_key",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_name",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "sms",
                table: "SmsNotifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                schema: "sms",
                table: "SmsNotifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_key",
                schema: "sms",
                table: "SmsNotifications",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "slack",
                table: "SlackNotifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                schema: "slack",
                table: "SlackNotifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_key",
                schema: "slack",
                table: "SlackNotifications",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "push",
                table: "PushNotifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                schema: "push",
                table: "PushNotifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "receipt_checked_at_utc",
                schema: "push",
                table: "PushNotifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_key",
                schema: "push",
                table: "PushNotifications",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "category",
                schema: "email",
                table: "EmailNotifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider_message_id",
                schema: "email",
                table: "EmailNotifications",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "template_key",
                schema: "email",
                table: "EmailNotifications",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                schema: "preferences",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    channel = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_preferences", x => new { x.user_id, x.category, x.channel });
                });

            migrationBuilder.CreateTable(
                name: "SkippedNotifications",
                schema: "preferences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    channel = table.Column<int>(type: "integer", nullable: false),
                    template_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    reason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_skipped_notifications", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "UserContacts",
                schema: "preferences",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    phone_verified = table.Column<bool>(type: "boolean", nullable: false),
                    whats_app_opt_in = table.Column<bool>(type: "boolean", nullable: false),
                    whats_app_opt_in_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "ka"),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_contacts", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "UserDevices",
                schema: "preferences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    platform = table.Column<int>(type: "integer", nullable: false),
                    push_token = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    os_permission = table.Column<int>(type: "integer", nullable: false),
                    app_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_devices", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_whats_app_notifications_user_id",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_notifications_user_id",
                schema: "sms",
                table: "SmsNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_slack_notifications_user_id",
                schema: "slack",
                table: "SlackNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_push_notifications_status_receipt_checked_at_utc",
                schema: "push",
                table: "PushNotifications",
                columns: new[] { "status", "receipt_checked_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_push_notifications_user_id",
                schema: "push",
                table: "PushNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_email_notifications_user_id",
                schema: "email",
                table: "EmailNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_skipped_notifications_created_at_utc",
                schema: "preferences",
                table: "SkippedNotifications",
                column: "created_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_skipped_notifications_user_id",
                schema: "preferences",
                table: "SkippedNotifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_devices_push_token",
                schema: "preferences",
                table: "UserDevices",
                column: "push_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_devices_user_id_device_id",
                schema: "preferences",
                table: "UserDevices",
                columns: new[] { "user_id", "device_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationPreferences",
                schema: "preferences");

            migrationBuilder.DropTable(
                name: "SkippedNotifications",
                schema: "preferences");

            migrationBuilder.DropTable(
                name: "UserContacts",
                schema: "preferences");

            migrationBuilder.DropTable(
                name: "UserDevices",
                schema: "preferences");

            migrationBuilder.DropIndex(
                name: "ix_whats_app_notifications_user_id",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropIndex(
                name: "ix_sms_notifications_user_id",
                schema: "sms",
                table: "SmsNotifications");

            migrationBuilder.DropIndex(
                name: "ix_slack_notifications_user_id",
                schema: "slack",
                table: "SlackNotifications");

            migrationBuilder.DropIndex(
                name: "ix_push_notifications_status_receipt_checked_at_utc",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropIndex(
                name: "ix_push_notifications_user_id",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropIndex(
                name: "ix_email_notifications_user_id",
                schema: "email",
                table: "EmailNotifications");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "language_code",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "parameters",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "template_key",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "template_name",
                schema: "whatsapp",
                table: "WhatsAppNotifications");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "sms",
                table: "SmsNotifications");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                schema: "sms",
                table: "SmsNotifications");

            migrationBuilder.DropColumn(
                name: "template_key",
                schema: "sms",
                table: "SmsNotifications");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "slack",
                table: "SlackNotifications");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                schema: "slack",
                table: "SlackNotifications");

            migrationBuilder.DropColumn(
                name: "template_key",
                schema: "slack",
                table: "SlackNotifications");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropColumn(
                name: "receipt_checked_at_utc",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropColumn(
                name: "template_key",
                schema: "push",
                table: "PushNotifications");

            migrationBuilder.DropColumn(
                name: "category",
                schema: "email",
                table: "EmailNotifications");

            migrationBuilder.DropColumn(
                name: "provider_message_id",
                schema: "email",
                table: "EmailNotifications");

            migrationBuilder.DropColumn(
                name: "template_key",
                schema: "email",
                table: "EmailNotifications");

            migrationBuilder.AddColumn<string>(
                name: "body",
                schema: "whatsapp",
                table: "WhatsAppNotifications",
                type: "character varying(4096)",
                maxLength: 4096,
                nullable: false,
                defaultValue: "");
        }
    }
}
