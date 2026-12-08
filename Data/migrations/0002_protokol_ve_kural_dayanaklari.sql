-- =====================================================================
--  Sürüm 2: Sürümlü ders protokolü (zorunlu dersler, seçmeli yuvalar,
--  dipnot muafiyetleri) ve kural sürümüyle birlikte saklanan yönerge dayanakları.
--  Mevcut veritabanlarında uygulama açılışında bir kez çalışır (Db.Migrate).
-- =====================================================================

-- Protokol (ör. Elektrik-Elektronik Müh. -> Bilgisayar Müh. ÇAP protokolü). Her değişiklik yeni sürümdür.
CREATE TABLE protocols (
    id                 BIGSERIAL PRIMARY KEY,
    program_type       VARCHAR(3)   NOT NULL CHECK (program_type IN ('CAP','YDP')),
    code               VARCHAR(40)  NOT NULL,             -- ör. EEM-BM
    title              VARCHAR(200) NOT NULL,
    source_department  VARCHAR(150),                      -- ana dal
    target_department  VARCHAR(150),                      -- çift ana dal
    version_no         INTEGER      NOT NULL,
    valid_from         DATE         NOT NULL,
    total_ects         NUMERIC(5,1) NOT NULL DEFAULT 0,
    state              VARCHAR(12)  NOT NULL DEFAULT 'taslak',  -- taslak | yururlukte | arsiv
    source_ref         VARCHAR(300),                      -- belge / karar dayanağı
    note               VARCHAR(1000),
    created_by         INTEGER,
    created_at         TIMESTAMP    NOT NULL,
    activated_by       INTEGER,
    activated_at       TIMESTAMP,
    UNIQUE (code, version_no)
);

-- Protokol kalemleri: belirli bir ders ya da bir teknik seçmeli yuvası
CREATE TABLE protocol_items (
    id            BIGSERIAL PRIMARY KEY,
    protocol_id   INTEGER      NOT NULL REFERENCES protocols(id),
    seq           SMALLINT     NOT NULL,
    item_type     VARCHAR(10)  NOT NULL CHECK (item_type IN ('ders','secmeli')),
    course_id     INTEGER      REFERENCES courses(id),    -- 'ders' için zorunlu
    slot_label    VARCHAR(150),                           -- 'secmeli' için (ör. 5. Yarıyıl Teknik Seçmeli Ders)
    semester      SMALLINT,
    ects          NUMERIC(4,1) NOT NULL,
    footnote_no   SMALLINT,
    state         VARCHAR(10)  NOT NULL DEFAULT 'aktif',  -- aktif | iptal (yalnızca taslakta)
    created_at    TIMESTAMP    NOT NULL
);

-- Protokol dipnotları (özel şartlı muafiyetler)
CREATE TABLE protocol_footnotes (
    id                  BIGSERIAL PRIMARY KEY,
    protocol_id         INTEGER      NOT NULL REFERENCES protocols(id),
    footnote_no         SMALLINT     NOT NULL,
    source_course_code  VARCHAR(20)  NOT NULL,            -- ana dalda alınması gereken ders
    source_course_name  VARCHAR(200) NOT NULL,
    source_note         VARCHAR(200),                     -- ör. 4. Yarıyıl Teknik Seçmeli
    target_course_id    INTEGER      REFERENCES courses(id), -- muaf sayılan ders
    protocol_item_id    INTEGER      REFERENCES protocol_items(id), -- dipnotun bağlı olduğu kalem/yuva
    text                VARCHAR(1000) NOT NULL,
    state               VARCHAR(10)  NOT NULL DEFAULT 'aktif',
    created_at          TIMESTAMP    NOT NULL,
    UNIQUE (protocol_id, footnote_no)
);

ALTER TABLE students        ADD COLUMN protocol_id      INTEGER REFERENCES protocols(id);
ALTER TABLE student_courses ADD COLUMN protocol_item_id INTEGER REFERENCES protocol_items(id);

-- Öğrenciye uygulanan dipnot muafiyetleri (iptal edilebilir, silinemez)
CREATE TABLE student_exemptions (
    id                BIGSERIAL PRIMARY KEY,
    student_id        INTEGER      NOT NULL REFERENCES students(id),
    footnote_id       INTEGER      NOT NULL REFERENCES protocol_footnotes(id),
    course_id         INTEGER      NOT NULL REFERENCES courses(id),       -- muaf sayılan ders
    enrollment_id     INTEGER      REFERENCES enrollments(id),            -- oluşturulan 'muaf' kaydı
    source_term_id    INTEGER      REFERENCES terms(id),                  -- ana dal dersinin alındığı dönem
    source_grade      VARCHAR(3),
    document_id       INTEGER      REFERENCES documents(id),              -- Özel Şartlı Ders Muafiyeti Formu
    reason            VARCHAR(500) NOT NULL,
    state             VARCHAR(10)  NOT NULL DEFAULT 'gecerli',            -- gecerli | iptal
    cancel_reason     VARCHAR(500),
    created_by        INTEGER      NOT NULL,
    created_at        TIMESTAMP    NOT NULL,
    cancelled_by      INTEGER,
    cancelled_at      TIMESTAMP
);

-- Kural sürümüyle birlikte saklanan yönerge dayanakları: {"parametre": "ÇAP Yönergesi md. 9/1-e", ...}
ALTER TABLE rule_sets ADD COLUMN refs TEXT;

CREATE INDEX ix_pitems_protocol ON protocol_items(protocol_id);
CREATE INDEX ix_sex_student     ON student_exemptions(student_id);

CREATE TRIGGER trg_protocols_nodel BEFORE DELETE ON protocols FOR EACH ROW EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_protocols_notrunc BEFORE TRUNCATE ON protocols FOR EACH STATEMENT EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_protocol_items_nodel BEFORE DELETE ON protocol_items FOR EACH ROW EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_protocol_items_notrunc BEFORE TRUNCATE ON protocol_items FOR EACH STATEMENT EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_protocol_footnotes_nodel BEFORE DELETE ON protocol_footnotes FOR EACH ROW EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_protocol_footnotes_notrunc BEFORE TRUNCATE ON protocol_footnotes FOR EACH STATEMENT EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_student_exemptions_nodel BEFORE DELETE ON student_exemptions FOR EACH ROW EXECUTE FUNCTION cap_no_delete();
CREATE TRIGGER trg_student_exemptions_notrunc BEFORE TRUNCATE ON student_exemptions FOR EACH STATEMENT EXECUTE FUNCTION cap_no_delete();
