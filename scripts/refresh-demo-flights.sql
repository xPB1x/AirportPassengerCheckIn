-- PostgreSQL. Запускайте перед показом в демонстрационной базе.
-- Меняются только даты вылета и прилёта. Смещения отсчитываются от начала запроса.
-- Если номер рейса повторяется, скрипт пропустит его и покажет причину.
WITH schedule(number, departure_offset, fallback_duration) AS (
    VALUES
        ('SU0001', interval '3 hours',  interval '3 hours 55 minutes'),
        ('SU0002', interval '9 hours',  interval '3 hours 40 minutes'),
        ('SU0011', interval '5 hours',  interval '1 hour 50 minutes'),
        ('SU0012', interval '8 hours',  interval '1 hour 50 minutes'),
        ('SU0021', interval '12 hours', interval '3 hours 50 minutes'),
        ('SU0022', interval '18 hours', interval '3 hours 40 minutes'),
        ('SU0031', interval '25 hours', interval '5 hours 25 minutes'),
        ('SU0032', interval '6 hours',  interval '5 hours 25 minutes')
),
targets AS (
    SELECT s.number, count(f."Id") AS matches, min(f."Id") AS flight_id,
           statement_timestamp() + s.departure_offset AS departure,
           s.fallback_duration
    FROM schedule s
    LEFT JOIN public."Flights" f ON f."FlightNumber" = s.number
    GROUP BY s.number, s.departure_offset, s.fallback_duration
),
updated AS (
    UPDATE public."Flights" f
    SET "DepartureTime" = t.departure,
        "ArrivalTime" = t.departure +
            CASE WHEN f."ArrivalTime" > f."DepartureTime"
                 THEN f."ArrivalTime" - f."DepartureTime"
                 ELSE t.fallback_duration
            END
    FROM targets t
    WHERE t.matches = 1 AND f."Id" = t.flight_id
    RETURNING f."Id", f."AircraftId", f."DepartureTime", f."ArrivalTime"
)
SELECT t.number AS "FlightNumber", u."Id" AS "FlightId", u."AircraftId",
       u."DepartureTime" AT TIME ZONE 'Europe/Moscow' AS "Вылет (МСК)",
       u."ArrivalTime" AT TIME ZONE 'Europe/Moscow' AS "Прилёт (МСК)",
       CASE WHEN t.matches = 0 THEN 'Рейс не найден'
            WHEN t.matches > 1 THEN 'Номер повторяется, рейсы пропущены'
            WHEN u."Id" IS NULL THEN 'Рейс не обновлён'
            WHEN u."DepartureTime" > statement_timestamp() + interval '24 hours'
                THEN 'Регистрация ещё не открыта'
            ELSE 'Регистрация открыта'
       END AS "Результат"
FROM targets t
LEFT JOIN updated u ON u."Id" = t.flight_id
ORDER BY t.departure;
