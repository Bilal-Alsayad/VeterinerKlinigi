-- Yönetici şifresini belirler veya değiştirir. Şifre sadece buradan, veritabanında değiştirilir.
--
-- Kullanım (pgAdmin > Query Tool veya psql):
--   1. Aşağıdaki "yeni_sifre" ve gerekiyorsa "admin_eposta" değerini yazın.
--   2. Uygulamanın veritabanında çalıştırın.
--   3. Şifreyi yazdığınız dosyayı kaydetmeyin, commit etmeyin.
--
-- Şifre düz metin saklanmaz: ASP.NET Core Identity v3 biçiminde özeti yazılır
-- (PBKDF2, HMAC-SHA512, 100.000 tekrar, 16 byte rastgele tuz).
-- Şifre değişince açık yönetici oturumları en geç 1 dakika içinde kapanır.

CREATE EXTENSION IF NOT EXISTS pgcrypto;

DO $$
DECLARE
    admin_eposta text := 'g221210552@sakarya.edu.tr';
    yeni_sifre   text := 'BURAYA_YENI_SIFRE';

    tekrar  constant int := 100000;
    tuz     bytea := gen_random_bytes(16);
    anahtar bytea := convert_to(yeni_sifre, 'UTF8');
    u       bytea;
    t       bit(512);
    ozet    bytea;
    etkilenen int;
BEGIN
    IF yeni_sifre = 'BURAYA_YENI_SIFRE' OR length(yeni_sifre) = 0 THEN
        RAISE EXCEPTION 'Önce yeni_sifre değerini yazın.';
    END IF;

    -- PBKDF2'nin ilk bloğu (64 byte); ilk 32 byte'ı kullanılır.
    u := hmac(tuz || '\x00000001'::bytea, anahtar, 'sha512');
    t := ('x' || encode(u, 'hex'))::bit(512);
    FOR i IN 2..tekrar LOOP
        u := hmac(u, anahtar, 'sha512');
        t := t # ('x' || encode(u, 'hex'))::bit(512);
    END LOOP;

    SELECT decode(string_agg(lpad(to_hex(substring(t FROM n * 32 + 1 FOR 32)::bit(32)::bigint), 8, '0'), '' ORDER BY n), 'hex')
      INTO ozet
      FROM generate_series(0, 7) AS n;

    -- Biçim: 0x01 | özet türü (2 = SHA512) | tekrar | tuz uzunluğu | tuz | özet
    UPDATE "AspNetUsers" AS k
       SET "PasswordHash" = replace(encode(
               '\x01'::bytea || int4send(2) || int4send(tekrar) || int4send(16) || tuz || ozet, 'base64'), E'\n', ''),
           "SecurityStamp" = upper(encode(gen_random_bytes(20), 'hex')),
           "ConcurrencyStamp" = gen_random_uuid()::text,
           "AccessFailedCount" = 0,
           "LockoutEnd" = NULL
     WHERE k."NormalizedEmail" = upper(admin_eposta)
       AND EXISTS (SELECT 1
                     FROM "AspNetUserRoles" ur
                     JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
                    WHERE ur."UserId" = k."Id" AND r."Name" = 'Admin');

    GET DIAGNOSTICS etkilenen = ROW_COUNT;
    IF etkilenen <> 1 THEN
        RAISE EXCEPTION 'Yönetici hesabı bulunamadı: %', admin_eposta;
    END IF;

    RAISE NOTICE 'Yönetici şifresi değiştirildi.';
END $$;
