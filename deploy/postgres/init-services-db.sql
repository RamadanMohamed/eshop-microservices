-- One Postgres server, one database per service (Customer, Review, Shipping, Notification).
-- Runs once, the first time the servicesdb volume is created.
CREATE DATABASE "CustomerDb";
CREATE DATABASE "ReviewDb";
CREATE DATABASE "ShippingDb";
CREATE DATABASE "NotificationDb";
CREATE DATABASE "IdentityDb";
