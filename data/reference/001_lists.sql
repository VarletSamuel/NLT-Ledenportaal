-- Fixed lists. Change a name or add a line here and deploy again: this file runs whenever it changed.
-- Removing a line here doesn't remove it from the database, because older records may still use it.

INSERT INTO roles (code, name, can_log_in, requires_two_factor, sort_order) VALUES
    ('admin',      'Beheerder',    true,  true,  1),
    ('head_coach', 'Hoofdtrainer', true,  true,  2),
    ('coach',      'Trainer',      true,  false, 3),
    ('member',     'Lid',          false, false, 4),  -- for later: these two can't log in yet
    ('parent',     'Ouder',        false, false, 5)
ON CONFLICT (code) DO UPDATE SET
    name = EXCLUDED.name, can_log_in = EXCLUDED.can_log_in,
    requires_two_factor = EXCLUDED.requires_two_factor, sort_order = EXCLUDED.sort_order;

INSERT INTO sports (code, name, is_discipline, sort_order) VALUES
    ('swim',      'Zwemmen',  true,  1),
    ('bike',      'Fietsen',  true,  2),
    ('run',       'Lopen',    true,  3),
    ('triathlon', 'Triatlon', false, 4),
    ('duathlon',  'Duatlon',  false, 5),
    ('aquathlon', 'Aquatlon', false, 6),
    ('other',     'Andere',   false, 7)
ON CONFLICT (code) DO UPDATE SET
    name = EXCLUDED.name, is_discipline = EXCLUDED.is_discipline, sort_order = EXCLUDED.sort_order;

-- A new test type also needs its own fields in the API and the app.
INSERT INTO test_types (code, name, sport_code, sort_order) VALUES
    ('swim_20min',  'Zwemtest 20 minuten', 'swim', 1),
    ('bike_ftp',    'FTP-test fietsen',    'bike', 2),
    ('run_3km',     'Looptest 3 km',       'run',  3),
    ('run_lactate', 'Lactaattest lopen',   'run',  4)
ON CONFLICT (code) DO UPDATE SET
    name = EXCLUDED.name, sport_code = EXCLUDED.sport_code, sort_order = EXCLUDED.sort_order;

INSERT INTO ftp_protocols (code, name, sort_order) VALUES
    ('20min', '20 minuten all-out', 1),
    ('ramp',  'Ramptest',           2),
    ('other', 'Ander protocol',     3)
ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, sort_order = EXCLUDED.sort_order;

INSERT INTO trajectory_stages (code, name, sort_order) VALUES
    ('intake',    'Instap',         1),
    ('follow_up', 'Vervolgtraject', 2),
    ('selection', 'Selectie',       3)
ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, sort_order = EXCLUDED.sort_order;

INSERT INTO trajectory_decisions (code, name, sort_order) VALUES
    ('start', 'Start',  1),
    ('stay',  'Blijft', 2),
    ('stop',  'Stopt',  3)
ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, sort_order = EXCLUDED.sort_order;

INSERT INTO guardian_relations (code, name, sort_order) VALUES
    ('mother',      'Moeder',    1),
    ('father',      'Vader',     2),
    ('step_parent', 'Plusouder', 3),
    ('guardian',    'Voogd',     4),
    ('other',       'Andere',    5)
ON CONFLICT (code) DO UPDATE SET name = EXCLUDED.name, sort_order = EXCLUDED.sort_order;

-- Starting values only: the head coach changes these in the app, so an existing value stays.
INSERT INTO settings (key, value) VALUES
    ('report_mail_subject', 'Sportief rapport van {voornaam} ({periode})'),
    ('report_mail_body',
'Beste {voornaam}, beste ouder(s),

In bijlage vind je het sportief rapport van {voornaam} voor de periode {periode}.

Heb je vragen? Antwoord gerust op deze mail of spreek ons aan op training.

Sportieve groeten,
{afzender}
No Limit Team')
ON CONFLICT (key) DO NOTHING;
