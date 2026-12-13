-- ЛР 3.2 (6). Запити, що виконуються з Dapper.

-- Читання клієнтів з автоматичним відображенням рядків у ClientRow.
SELECT client_id AS ClientId, full_name AS FullName, email AS Email, phone AS Phone
FROM clients
ORDER BY client_id;

-- Додавання клієнта з параметрами Dapper.
INSERT INTO clients(full_name, email, phone) VALUES (@Name, @Email, @Phone);

-- Оновлення та видалення клієнта.
UPDATE clients SET full_name=@Name, email=@Email, phone=@Phone WHERE client_id=@Id;
DELETE FROM clients WHERE client_id=@Id;

-- JOIN турів, готелів і країн з мапінгом у JoinedTourRow.
SELECT t.tour_id AS TourId, t.tour_name AS TourName, c.country_name AS CountryName,
       h.city AS City, h.hotel_name AS HotelName, t.start_date AS StartDate,
       t.price_per_person AS PricePerPerson
FROM tours AS t
JOIN hotels AS h ON h.hotel_id=t.hotel_id
JOIN countries AS c ON c.country_id=h.country_id
ORDER BY t.start_date;

-- Фільтр за максимальною вартістю, значення @MaxPrice передається окремо від SQL.
SELECT t.tour_id AS TourId, t.tour_name AS TourName, c.country_name AS CountryName,
       t.start_date AS StartDate, t.price_per_person AS PricePerPerson
FROM tours AS t
JOIN hotels AS h ON h.hotel_id=t.hotel_id
JOIN countries AS c ON c.country_id=h.country_id
WHERE t.price_per_person <= @MaxPrice
ORDER BY t.price_per_person, t.start_date;

-- Агрегування кількості бронювань і загальної суми платежів для кожного туру.
SELECT t.tour_name AS TourName, COUNT(DISTINCT b.booking_id) AS BookingsCount,
       COALESCE(SUM(p.amount), 0) AS PaidTotal
FROM tours AS t
LEFT JOIN bookings AS b ON b.tour_id=t.tour_id
LEFT JOIN payments AS p ON p.booking_id=b.booking_id
GROUP BY t.tour_id, t.tour_name
ORDER BY PaidTotal DESC, t.tour_name;
