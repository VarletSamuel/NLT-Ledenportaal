-- A fictional club for local testing. Everyone here is made up.
-- All dates count back from today, so the current season always has data.
--
-- Logins (password for all of them: zwem-fiets-loop):
--   beheer@example.com        admin
--   hoofdtrainer@example.com  head coach
--   els@example.com           coach of Watergewenning and Jeugd A
--   sara@example.com          coach of Jeugd A and Jeugd B
--   koen@example.com          coach of Jeugd B, Selectie and Volwassenen

INSERT INTO users (email, normalized_email, first_name, last_name, password_hash, security_stamp, must_change_password)
SELECT email, upper(email), first_name, last_name,
       'AQAAAAIAAYagAAAAEIzY1Fvt0wmi/vlXQgdj2g4uivyDjOeVBV4HcJPHcXRCfr+54KtM9dXJUm68DGD+oQ==',
       gen_random_uuid()::text, false
FROM (VALUES
    ('beheer@example.com',       'Alex', 'Beheer'),
    ('hoofdtrainer@example.com', 'Tine', 'Stopwatch'),
    ('els@example.com',          'Els',  'Zwembad'),
    ('sara@example.com',         'Sara', 'Atletiekpiste'),
    ('koen@example.com',         'Koen', 'Kasseien')
) AS u (email, first_name, last_name);

INSERT INTO user_roles (user_id, role_code)
SELECT u.id, r.role_code
FROM (VALUES
    ('beheer@example.com',       'admin'),
    ('hoofdtrainer@example.com', 'head_coach'),
    ('hoofdtrainer@example.com', 'coach'),
    ('els@example.com',          'coach'),
    ('sara@example.com',         'coach'),
    ('koen@example.com',         'coach')
) AS r (email, role_code)
JOIN users u USING (email);

INSERT INTO groups (name, description, sort_order) VALUES
    ('Watergewenning', 'Vanaf 3 jaar: spelend wennen aan het water', 1),
    ('Jeugd A',        '7 tot en met 11 jaar',                       2),
    ('Jeugd B',        '12 tot en met 15 jaar',                      3),
    ('Selectie',       'Wedstrijdgroep',                             4),
    ('Volwassenen',    'Vanaf 16 jaar',                              5);

DO $$
DECLARE
    this_season_start date := make_date(
        extract(year FROM current_date)::int - CASE WHEN extract(month FROM current_date) >= 9 THEN 0 ELSE 1 END, 9, 1);
    s record;
    p record;
    m record;
    t record;
    c record;
    head_coach int := (SELECT id FROM users WHERE email = 'hoofdtrainer@example.com');
    els        int := (SELECT id FROM users WHERE email = 'els@example.com');
    sara       int := (SELECT id FROM users WHERE email = 'sara@example.com');
    koen       int := (SELECT id FROM users WHERE email = 'koen@example.com');
    new_member int;
    new_test   int;
    age        int;
    group_name text;
    coach      int;
    wobble     numeric;  -- small, repeatable variation, so the charts look real
    weight     numeric;
    run_time   numeric;
    lactate_base numeric;
BEGIN
    -- Thirteen seasons, from 1 September to 31 August: enough for a member who started at 3.
    INSERT INTO seasons (name, start_date, end_date)
    SELECT format('%s-%s', extract(year FROM d), extract(year FROM d) + 1),
           d::date, (d + interval '1 year' - interval '1 day')::date
    FROM generate_series(this_season_start - interval '12 years', this_season_start, interval '1 year') AS d;

    FOR s IN SELECT * FROM seasons LOOP
        INSERT INTO group_coaches (group_id, season_id, user_id)
        SELECT g.id, s.id, x.user_id
        FROM (VALUES
            ('Watergewenning', els), ('Jeugd A', els), ('Jeugd A', sara), ('Jeugd B', sara), ('Jeugd B', koen),
            ('Selectie', koen), ('Selectie', head_coach), ('Volwassenen', koen)
        ) AS x (group_name, user_id)
        JOIN groups g ON g.name = x.group_name;
    END LOOP;

    -- age: at the start of this season. since: age when they joined. top: goes to the selection group from 13.
    FOR p IN SELECT * FROM (VALUES
        ('Lotte',  'Golfslag',     'v', 15,  3, true,  'An',     'Peter'),
        ('Wout',   'Golfslag',     'm', 12,  4, false, 'An',     'Peter'),
        ('Fien',   'Wielewaal',    'v', 14,  8, true,  'Greet',  NULL),
        ('Jasper', 'Trapper',      'm', 16,  9, true,  NULL,     'Luc'),
        ('Noor',   'Duinloper',    'v', 13,  7, false, 'Samira', 'Karim'),
        ('Milan',  'Kettingblad',  'm', 11,  6, false, 'Ilse',   'Bart'),
        ('Elise',  'Vlinderslag',  'v', 10,  5, false, 'Nele',   NULL),
        ('Seppe',  'Zadelpen',     'm',  9,  6, false, 'Joke',   'Stijn'),
        ('Julie',  'Crawl',        'v',  8,  4, false, 'Katrien','Wim'),
        ('Kobe',   'Startblok',    'm',  7,  3, false, NULL,     'Geert'),
        ('Nora',   'Zwembril',     'v',  5,  3, false, 'Leen',   'Tom'),
        ('Vic',    'Badmuts',      'm',  4,  3, false, 'Sofie',  'Jan'),
        ('Mila',   'Plons',        'v',  3,  3, false, 'Eva',    NULL),
        ('Arne',   'Tijdrit',      'm', 17, 10, true,  'Mieke',  'Dirk'),
        ('Émilie', 'Spurt',        'v', 16, 11, false, 'Claire', 'Yves'),
        ('Rune',   'Wisselzone',   'm', 14, 12, false, 'Lies',   'Koenraad'),
        ('Hanne',  'Eindmeet',     'v', 12, 10, false, 'Tinne',  NULL),
        ('Thomas', 'Kilometer',    'm', 34, 30, false, NULL,     NULL),
        ('Karen',  'Marathon',     'v', 41, 36, false, NULL,     NULL),
        ('Dries',  'Hartslag',     'm', 28, 26, false, NULL,     NULL),
        ('Ann',    'Rustdag',      'v', 45, 40, false, NULL,     NULL),
        ('Bram',   'Bidon',        'm', 15, 13, false, 'Veerle', 'Johan')
    ) AS v (first_name, last_name, gender, age, since, top, mother, father)
    LOOP
        INSERT INTO members (first_name, last_name, birth_date, gender, email, phone, joined_on, left_on, consent_date, consent_given_by)
        VALUES (
            p.first_name, p.last_name,
            (this_season_start - make_interval(years => p.age, months => 2 + length(p.last_name) % 9, days => length(p.first_name) * 3))::date,
            p.gender,
            CASE WHEN p.age >= 14 THEN lower(translate(p.first_name, 'É', 'E')) || '.' || lower(p.last_name) || '@example.com' END,
            CASE WHEN p.age >= 16 THEN '0470 00 00 ' || p.age END,
            (this_season_start - make_interval(years => p.age - p.since) + interval '9 days')::date,
            CASE WHEN p.last_name = 'Rustdag' THEN (this_season_start - interval '2 months')::date END,
            CASE WHEN p.last_name NOT IN ('Bidon', 'Plons') THEN (this_season_start - make_interval(years => p.age - p.since) + interval '9 days')::date END,
            CASE WHEN p.last_name NOT IN ('Bidon', 'Plons') THEN
                CASE WHEN p.since >= 16 THEN 'Zelf' ELSE coalesce(p.mother, p.father) || ' ' || p.last_name END END
        ) RETURNING id INTO new_member;

        IF p.mother IS NOT NULL THEN
            INSERT INTO guardians (first_name, last_name, email, phone)
            SELECT p.mother, p.last_name, lower(p.mother || '.' || p.last_name) || '@example.com', '0470 11 00 ' || lpad(new_member::text, 2, '0')
            WHERE NOT EXISTS (SELECT FROM guardians g WHERE g.first_name = p.mother AND g.last_name = p.last_name);
            INSERT INTO member_guardians (member_id, guardian_id, relation_code)
            SELECT new_member, g.id, 'mother' FROM guardians g WHERE g.first_name = p.mother AND g.last_name = p.last_name;
        END IF;
        IF p.father IS NOT NULL THEN
            INSERT INTO guardians (first_name, last_name, email, phone)
            SELECT p.father, p.last_name, lower(p.father || '.' || p.last_name) || '@example.com', '0470 22 00 ' || lpad(new_member::text, 2, '0')
            WHERE NOT EXISTS (SELECT FROM guardians g WHERE g.first_name = p.father AND g.last_name = p.last_name);
            INSERT INTO member_guardians (member_id, guardian_id, relation_code, receives_reports)
            SELECT new_member, g.id, 'father', p.last_name <> 'Wisselzone' FROM guardians g WHERE g.first_name = p.father AND g.last_name = p.last_name;
        END IF;

        -- One group per season, by age.
        FOR s IN
            SELECT *, p.age - extract(year FROM age(this_season_start, start_date))::int AS age_then FROM seasons ORDER BY start_date
        LOOP
            CONTINUE WHEN s.age_then < p.since;
            CONTINUE WHEN s.start_date = this_season_start AND p.last_name IN ('Bidon', 'Rustdag');
            group_name := CASE
                WHEN s.age_then < 7            THEN 'Watergewenning'
                WHEN s.age_then < 12           THEN 'Jeugd A'
                WHEN p.top AND s.age_then >= 13 THEN 'Selectie'
                WHEN s.age_then < 16           THEN 'Jeugd B'
                ELSE 'Volwassenen' END;
            INSERT INTO group_memberships (member_id, group_id, season_id, start_date, end_date)
            SELECT new_member, g.id, s.id,
                   greatest(s.start_date, (SELECT joined_on FROM members WHERE id = new_member)),
                   CASE WHEN p.last_name = 'Rustdag' AND s.start_date = this_season_start - interval '1 year'
                        THEN (this_season_start - interval '2 months')::date END
            FROM groups g WHERE g.name = group_name;
        END LOOP;

        -- Trajectory: instap when they join, vervolgtraject from 9, selectie from 13.
        IF p.since < 16 THEN
            INSERT INTO trajectory_steps (member_id, stage_code, decision_code, decision_date, reason, decided_by)
            SELECT new_member, 'intake', 'start', joined_on, NULL, head_coach FROM members WHERE id = new_member;
            IF p.age >= 9 AND p.since < 9 THEN
                INSERT INTO trajectory_steps (member_id, stage_code, decision_code, decision_date, reason, decided_by)
                VALUES (new_member, 'follow_up', 'start', this_season_start - make_interval(years => p.age - 9) + interval '20 days',
                        'Zwemt 200 m zonder stoppen en komt graag naar training.', head_coach);
            END IF;
            IF p.top AND p.age >= 13 THEN
                INSERT INTO trajectory_steps (member_id, stage_code, decision_code, decision_date, reason, decided_by)
                VALUES (new_member, 'selection', 'start', this_season_start - make_interval(years => p.age - 13) + interval '25 days',
                        'Haalt de richttijden op de drie testen.', head_coach);
            END IF;
        END IF;
    END LOOP;

    -- Halfway through last season, Hanne moved up a group.
    UPDATE group_memberships gm SET end_date = this_season_start - interval '236 days'
    FROM members mb, seasons se
    WHERE mb.id = gm.member_id AND se.id = gm.season_id AND mb.last_name = 'Eindmeet'
      AND se.start_date = this_season_start - interval '1 year';
    INSERT INTO group_memberships (member_id, group_id, season_id, start_date)
    SELECT mb.id, g.id, se.id, this_season_start - interval '235 days'
    FROM members mb, groups g, seasons se
    WHERE mb.last_name = 'Eindmeet' AND g.name = 'Jeugd B' AND se.start_date = this_season_start - interval '1 year';

    -- Tests in October and April of every season, from the age of 10.
    FOR t IN
        SELECT (se.start_date + x.after)::date AS test_date, x.is_autumn
        FROM seasons se, (VALUES (interval '40 days', true), (interval '220 days', false)) AS x (after, is_autumn)
        WHERE se.start_date + x.after <= current_date
        ORDER BY 1
    LOOP
        FOR m IN
            SELECT mb.*, extract(year FROM age(t.test_date, mb.birth_date))::int AS years, gm.group_id
            FROM members mb
            JOIN group_memberships gm ON gm.member_id = mb.id
            JOIN seasons se ON se.id = gm.season_id
            WHERE t.test_date BETWEEN gm.start_date AND coalesce(gm.end_date, se.end_date)
        LOOP
            CONTINUE WHEN m.years < 10;
            age := least(m.years, 19);
            wobble := ((m.id * 7 + extract(doy FROM t.test_date)::int + extract(year FROM t.test_date)::int * 3) % 7 - 3)::numeric;
            coach := (SELECT gc.user_id FROM group_coaches gc JOIN seasons se ON se.id = gc.season_id
                      WHERE gc.group_id = m.group_id AND t.test_date BETWEEN se.start_date AND se.end_date ORDER BY gc.user_id DESC LIMIT 1);

            INSERT INTO tests (member_id, test_type_code, test_date, location, coach_id, weather, duration_s, distance_m, created_by)
            VALUES (m.id, 'swim_20min', t.test_date, 'Zwembad', coach, 'Binnen', 1200,
                    round((480 + 85 * (age - 9) + 12 * wobble + 6 * (m.id % 5)) / 25) * 25, coach);

            run_time := round(1010 - 32 * (age - 9) + 5 * wobble + 9 * (m.id % 6) + CASE WHEN m.years > 30 THEN (m.years - 30) * 4 ELSE 0 END);
            INSERT INTO tests (member_id, test_type_code, test_date, location, coach_id, weather, duration_s, created_by)
            VALUES (m.id, 'run_3km', t.test_date + 7, 'Atletiekpiste', coach,
                    (ARRAY['Droog, 12 °C', 'Bewolkt, 9 °C', 'Lichte regen, 10 °C', 'Zonnig, 16 °C'])[1 + (extract(year FROM t.test_date)::int + CASE WHEN t.is_autumn THEN 0 ELSE 1 END) % 4],
                    run_time, coach);

            IF m.years >= 12 THEN
                weight := CASE WHEN m.years > 19 THEN 64 + m.id % 14 ELSE 38 + 4.2 * (m.years - 12) + m.id % 5 END;
                INSERT INTO tests (member_id, test_type_code, test_date, location, coach_id, weather, ftp_watts, ftp_protocol_code, weight_kg, average_heart_rate, created_by)
                VALUES (m.id, 'bike_ftp', t.test_date + 14, 'Clublokaal, op de rollen', coach, 'Binnen',
                        round(weight * (2.3 + 0.17 * (age - 12) + 0.03 * wobble)),
                        CASE WHEN t.is_autumn THEN '20min' ELSE 'ramp' END, weight, 176 + wobble::int, coach);
            END IF;

            IF m.years >= 14 AND m.group_id = (SELECT id FROM groups WHERE name = 'Selectie') THEN
                INSERT INTO tests (member_id, test_type_code, test_date, location, coach_id, weather, notes, created_by)
                VALUES (m.id, 'run_lactate', t.test_date + 21, 'Atletiekpiste', head_coach, 'Droog, windstil', '5 blokken van 1000 m', head_coach)
                RETURNING id INTO new_test;
                lactate_base := 1.0 + 0.1 * (m.id % 3);
                INSERT INTO lactate_steps (test_id, step_no, pace_s_per_km, lactate_mmol, heart_rate)
                SELECT new_test, n, 345 - 20 * n - 6 * (age - 14) - CASE WHEN t.is_autumn THEN 0 ELSE 5 END,
                       round(lactate_base + 0.28 * exp(0.58 * n), 1), 128 + 11 * n + m.id % 4
                FROM generate_series(1, 5) AS n;
            END IF;
        END LOOP;
    END LOOP;
    DELETE FROM tests WHERE test_date > current_date;

    -- Two competitions per season, for the last five seasons.
    FOR s IN SELECT * FROM seasons WHERE start_date >= this_season_start - interval '4 years' ORDER BY start_date LOOP
        FOR c IN
            SELECT * FROM (VALUES
                ('Aquatlon Proefdorp',             (s.start_date + interval '33 days')::date,  'Proefdorp',     'aquathlon', 'Zwemmen 400 m, lopen 2,5 km'),
                ('Jeugdtriatlon Voorbeeldstad',    (s.start_date + interval '262 days')::date, 'Voorbeeldstad', 'triathlon', '1/8 triatlon')
            ) AS v (name, day, place, sport, event)
            WHERE v.day <= current_date
        LOOP
            INSERT INTO competitions (name, competition_date, location, sport_code, created_by)
            VALUES (c.name, c.day, c.place, c.sport, head_coach);

            INSERT INTO competition_results (competition_id, member_id, event, category, status, total_s, swim_s, t1_s, bike_s, t2_s, run_s, overall_rank, category_rank, created_by)
            SELECT (SELECT id FROM competitions WHERE name = c.name AND competition_date = c.day), r.id, c.event,
                   CASE WHEN r.years >= 18 THEN 'Senioren' WHEN r.years >= 14 THEN 'Jeugd B' ELSE 'Jeugd A' END,
                   CASE WHEN r.dnf THEN 'dnf' ELSE 'finished' END,
                   CASE WHEN r.dnf THEN NULL WHEN c.sport = 'triathlon' THEN r.swim + 75 + r.bike + 55 + r.run ELSE r.swim + 60 + r.run END,
                   r.swim,
                   CASE WHEN c.sport = 'triathlon' THEN 75 ELSE 60 END,
                   CASE WHEN c.sport = 'triathlon' THEN r.bike END,
                   CASE WHEN c.sport = 'triathlon' AND NOT r.dnf THEN 55 END,
                   CASE WHEN NOT r.dnf THEN r.run END,
                   CASE WHEN NOT r.dnf THEN 4 + (r.id * 11 + extract(year FROM c.day)::int) % 60 END,
                   CASE WHEN NOT r.dnf THEN 1 + (r.id * 5 + extract(year FROM c.day)::int) % 14 END,
                   head_coach
            FROM (
                SELECT mb.id, extract(year FROM age(c.day, mb.birth_date))::int AS years,
                       560 - 16 * least(extract(year FROM age(c.day, mb.birth_date))::int, 18) + mb.id * 3 AS swim,
                       2450 - 48 * least(extract(year FROM age(c.day, mb.birth_date))::int, 18) + mb.id * 7 AS bike,
                       1000 - 22 * least(extract(year FROM age(c.day, mb.birth_date))::int, 18) + mb.id * 4 AS run,
                       (mb.id + extract(year FROM c.day)::int) % 11 = 0 AS dnf
                FROM members mb
                JOIN group_memberships gm ON gm.member_id = mb.id AND gm.season_id = s.id
                WHERE c.day BETWEEN gm.start_date AND coalesce(gm.end_date, s.end_date)
            ) r
            WHERE r.years BETWEEN 10 AND 40;
        END LOOP;
    END LOOP;

    -- Feedback with all three levels of visibility.
    INSERT INTO feedback (member_id, author_id, feedback_date, sport_code, visibility, body)
    SELECT mb.id, x.author_id, least((this_season_start + x.after)::date, current_date), x.sport, x.visibility, x.body
    FROM (VALUES
        ('Golfslag',    'Lotte',  koen,       interval '30 days',  'bike', 'shared',     'Lotte rijdt technisch sterk en durft in een groep te rijden. Werkpunt: vroeger schakelen voor een bocht.'),
        ('Golfslag',    'Lotte',  head_coach, interval '45 days',  'run',  'shared',     'Mooie vooruitgang op de 3 km. We houden dit tempo aan en bouwen de duurloop rustig op.'),
        ('Golfslag',    'Lotte',  koen,       interval '60 days',  NULL,   'coaches',    'Combineert drie sporten met school. Samen opletten dat ze genoeg rust neemt.'),
        ('Golfslag',    'Lotte',  head_coach, interval '61 days',  NULL,   'head_coach', 'Kandidaat voor het provinciale team. Eerst met de ouders bespreken.'),
        ('Golfslag',    'Lotte',  koen,       interval '-120 days','swim', 'shared',     'De keerpunten gaan een stuk vlotter dan vorig jaar.'),
        ('Golfslag',    'Wout',   sara,       interval '35 days',  'swim', 'shared',     'Wout zwemt een vlotte crawl. Ademen langs twee kanten wordt het volgende doel.'),
        ('Wielewaal',   'Fien',   koen,       interval '40 days',  'bike', 'shared',     'Sterke eindsprint. We werken aan een gelijkmatig tempo.'),
        ('Duinloper',   'Noor',   sara,       interval '42 days',  'run',  'shared',     'Noor loopt met plezier en trekt de groep mee.'),
        ('Duinloper',   'Noor',   sara,       interval '43 days',  NULL,   'coaches',    'Overweegt de overstap naar de selectie. Graag in het oog houden.'),
        ('Kettingblad', 'Milan',  sara,       interval '38 days',  'swim', 'shared',     'Milan heeft zijn beenslag sterk verbeterd.'),
        ('Crawl',       'Julie',  els,        interval '28 days',  'swim', 'shared',     'Julie zwemt nu 100 meter zonder stoppen. Heel knap!'),
        ('Badmuts',     'Vic',    els,        interval '25 days',  'swim', 'shared',     'Vic durft met zijn hoofd onder water en springt zelf van de kant.'),
        ('Zwembril',    'Nora',   els,        interval '26 days',  'swim', 'shared',     'Nora drijft op haar rug zonder hulp.')
    ) AS x (last_name, first_name, author_id, after, sport, visibility, body)
    JOIN members mb ON mb.last_name = x.last_name AND mb.first_name = x.first_name;
END $$;
