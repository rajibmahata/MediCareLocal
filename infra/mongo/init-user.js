// Runs once, on an empty data folder. The app never uses the root user.
const target = db.getSiblingDB('medicarelocal');
target.createUser({
  user: process.env.MONGO_APP_USER,
  pwd: process.env.MONGO_APP_PASSWORD,
  roles: [{ role: 'readWrite', db: 'medicarelocal' }],
});
