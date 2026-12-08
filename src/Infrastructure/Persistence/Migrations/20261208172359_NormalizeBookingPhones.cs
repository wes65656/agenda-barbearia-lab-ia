using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaBarbearia.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeBookingPhones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "BookingContacts"
                SET "WhatsApp" = regexp_replace("WhatsApp",
                    '^(55|0)?([1-9][0-9]([2-5][0-9]{7}|9[0-9]{8}))$', '55\2')
                WHERE "WhatsApp" ~ '^(55|0)?([1-9][0-9]([2-5][0-9]{7}|9[0-9]{8}))$'
                  AND "WhatsApp" !~ '^55[1-9][0-9]([2-5][0-9]{7}|9[0-9]{8})$';
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Original dialing prefixes cannot be reconstructed. The previous schema accepts canonical numbers.
        }
    }
}
