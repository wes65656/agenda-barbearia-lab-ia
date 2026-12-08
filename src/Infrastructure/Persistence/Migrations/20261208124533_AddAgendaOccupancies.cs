using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaBarbearia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAgendaOccupancies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");

            migrationBuilder.CreateTable(
                name: "AgendaOccupancies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BarberId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ReleasedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ServiceName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ServiceDurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    ServicePriceInCents = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgendaOccupancies", x => x.Id);
                    table.CheckConstraint("CK_AgendaOccupancies_DurationMatchesInterval", "\"Kind\" <> 'Booking' OR \"EndUtc\" = \"StartUtc\" + (\"ServiceDurationMinutes\" * INTERVAL '1 minute')");
                    table.CheckConstraint("CK_AgendaOccupancies_Interval", "\"EndUtc\" > \"StartUtc\"");
                    table.CheckConstraint("CK_AgendaOccupancies_Kind", "\"Kind\" IN ('Booking', 'Block')");
                    table.CheckConstraint("CK_AgendaOccupancies_KindFields", "(\"Kind\" = 'Booking' AND \"ServiceId\" IS NOT NULL AND \"ServiceName\" IS NOT NULL AND \"ServiceDurationMinutes\" IS NOT NULL AND \"ServiceDurationMinutes\" > 0 AND (\"ServicePriceInCents\" IS NULL OR \"ServicePriceInCents\" >= 0)) OR (\"Kind\" = 'Block' AND \"ServiceId\" IS NULL AND \"ServiceName\" IS NULL AND \"ServiceDurationMinutes\" IS NULL AND \"ServicePriceInCents\" IS NULL)");
                    table.CheckConstraint("CK_AgendaOccupancies_ServiceDuration", "\"ServiceDurationMinutes\" IS NULL OR (\"ServiceDurationMinutes\" > 0 AND \"ServiceDurationMinutes\" % 30 = 0)");
                    table.ForeignKey(
                        name: "FK_AgendaOccupancies_AspNetUsers_BarberId",
                        column: x => x.BarberId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BookingContacts",
                columns: table => new
                {
                    OccupancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    WhatsApp = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingContacts", x => x.OccupancyId);
                    table.CheckConstraint("CK_BookingContacts_WhatsAppDigits", "\"WhatsApp\" ~ '^[0-9]{10,13}$'");
                    table.ForeignKey(
                        name: "FK_BookingContacts_AgendaOccupancies_OccupancyId",
                        column: x => x.OccupancyId,
                        principalTable: "AgendaOccupancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgendaOccupancies_BarberId_StartUtc",
                table: "AgendaOccupancies",
                columns: new[] { "BarberId", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BookingContacts_WhatsApp",
                table: "BookingContacts",
                column: "WhatsApp");

            migrationBuilder.Sql("ALTER TABLE \"AgendaOccupancies\" ADD CONSTRAINT \"EX_AgendaOccupancies_Barber_ActiveInterval\" EXCLUDE USING gist (\"BarberId\" WITH =, tstzrange(\"StartUtc\", \"EndUtc\", '[)') WITH &&) WHERE (\"ReleasedAtUtc\" IS NULL);");
            migrationBuilder.Sql("""
                CREATE FUNCTION ensure_booking_contact_exists() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW."Kind" = 'Booking' AND NOT EXISTS (
                        SELECT 1 FROM "BookingContacts" WHERE "OccupancyId" = NEW."Id"
                    ) THEN
                        RAISE EXCEPTION 'Booking contact is required'
                            USING ERRCODE = '23514', CONSTRAINT = 'CK_AgendaOccupancies_BookingContact';
                    END IF;
                    RETURN NULL;
                END;
                $$;

                CREATE CONSTRAINT TRIGGER TR_AgendaOccupancies_RequireBookingContact
                AFTER INSERT ON "AgendaOccupancies"
                DEFERRABLE INITIALLY DEFERRED
                FOR EACH ROW EXECUTE FUNCTION ensure_booking_contact_exists();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS ensure_booking_contact_exists();");
            migrationBuilder.DropTable(
                name: "BookingContacts");

            migrationBuilder.DropTable(
                name: "AgendaOccupancies");
        }
    }
}
