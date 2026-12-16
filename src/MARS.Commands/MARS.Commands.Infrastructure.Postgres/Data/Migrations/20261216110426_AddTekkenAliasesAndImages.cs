using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MARS.Commands.Infrastructure.Postgres.Data.Migrations;

/// <inheritdoc />
public partial class _20261216110426_AddTekkenAliasesAndImages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TekkenCharacterAliases",
            schema: "commands",
            columns: table => new
            {
                CharacterSlug = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Alias = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey(
                    "PK_TekkenCharacterAliases",
                    x => new { x.CharacterSlug, x.Alias }
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "TekkenCharacterImages",
            schema: "commands",
            columns: table => new
            {
                CharacterSlug = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                ContentType = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false
                ),
                SourceUrl = table.Column<string>(
                    type: "character varying(512)",
                    maxLength: 512,
                    nullable: false
                ),
                ETag = table.Column<string>(
                    type: "character varying(128)",
                    maxLength: 128,
                    nullable: false
                ),
                UpdatedAtUtc = table.Column<DateTimeOffset>(
                    type: "timestamp with time zone",
                    nullable: false
                ),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TekkenCharacterImages", x => x.CharacterSlug);
                table.ForeignKey(
                    name: "FK_TekkenCharacterImages_TekkenCharacters_CharacterSlug",
                    column: x => x.CharacterSlug,
                    principalSchema: "commands",
                    principalTable: "TekkenCharacters",
                    principalColumn: "Slug",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "IX_TekkenCharacterAliases_Alias",
            schema: "commands",
            table: "TekkenCharacterAliases",
            column: "Alias",
            unique: true
        );

        migrationBuilder.Sql(
            """
            INSERT INTO commands."TekkenCharacterAliases" ("CharacterSlug", "Alias")
            VALUES
            ('alisa', 'ali'),
            ('alisa', 'als'),
            ('anna', 'ann'),
            ('anna', 'annochka'),
            ('anna', 'anya'),
            ('armor-king', 'armorking'),
            ('armor-king', 'amk'),
            ('armor-king', 'ak'),
            ('armor-king', 'armor king'),
            ('armor-king', 'armor'),
            ('asuka', 'asu'),
            ('bryan', 'bry'),
            ('bryan', 'brayn'),
            ('claudio', 'cld'),
            ('claudio', 'cla'),
            ('clive', 'rosfield'),
            ('clive', 'clivers'),
            ('clive', 'cliverosfield'),
            ('clive', 'cliventura'),
            ('devil-jin', 'dj'),
            ('devil-jin', 'deviljin'),
            ('devil-jin', 'dvj'),
            ('devil-jin', 'devil jin'),
            ('devil-jin', 'devil'),
            ('dragunov', 'drag'),
            ('dragunov', 'sergei'),
            ('dragunov', 'dragu'),
            ('eddy', 'edd'),
            ('eddy', 'ed'),
            ('feng', 'fen'),
            ('hwoarang', 'hwo'),
            ('jack-8', 'j8'),
            ('jack-8', 'jack 8'),
            ('jack-8', 'jack'),
            ('jack-8', 'jack7'),
            ('jack-8', 'j7'),
            ('jin', 'jim'),
            ('kazuya', 'kaz'),
            ('kazuya', 'kazze'),
            ('kazuya', 'masku'),
            ('king', 'kin'),
            ('kuma', 'karhu'),
            ('kuma', 'bear'),
            ('lars', 'lar'),
            ('law', 'marshall'),
            ('lee', 'violet'),
            ('lili', 'lil'),
            ('lidia', 'lid'),
            ('lidia', 'lidl'),
            ('lidia', 'lydia'),
            ('lidia', 'lydya'),
            ('raven', 'masterraven'),
            ('raven', 'mraven'),
            ('raven', 'maven'),
            ('raven', 'mrv'),
            ('raven', 'mr'),
            ('raven', 'master raven'),
            ('raven', 'master'),
            ('nina', 'nin'),
            ('shaheen', 'sha'),
            ('steve', 'stv'),
            ('steve', 'ste'),
            ('steve', 'fox'),
            ('yoshimitsu', 'yoshi'),
            ('yoshimitsu', 'manji'),
            ('yoshimitsu', 'yos'),
            ('xiaoyu', 'xiao'),
            ('xiaoyu', 'ling'),
            ('zafina', 'zaffy'),
            ('zafina', 'zaf'),
            ('fahkumram', 'fah'),
            ('fahkumram', 'fahkum'),
            ('fahkumram', 'fahk'),
            ('fahkumram', 'fak'),
            ('leroy', 'ler'),
            ('azucena', 'azu'),
            ('victor', 'vic'),
            ('victor', 'victorian'),
            ('victor', 'viktoriues'),
            ('reina', 'rheina'),
            ('heihachi', 'hei'),
            ('heihachi', 'hachi'),
            ('miary-zo', 'miary zoo'),
            ('miary-zo', 'mara'),
            ('miary-zo', 'miara'),
            ('miary-zo', 'miary'),
            ('miary-zo', 'mimiry'),
            ('miary-zo', 'zo'),
            ('miary-zo', 'zozo'),
            ('miary-zo', 'zoo'),
            ('miary-zo', 'zooo'),
            ('miary-zo', 'masha'),
            ('miary-zo', 'marishka'),
            ('miary-zo', 'marima')
            ON CONFLICT DO NOTHING;
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "TekkenCharacterAliases", schema: "commands");

        migrationBuilder.DropTable(name: "TekkenCharacterImages", schema: "commands");
    }
}
