import http from 'k6/http';
import { check, sleep } from 'k6';
import { htmlReport } from "https://raw.githubusercontent.com/benc-uk/k6-reporter/main/dist/bundle.js";
import { textSummary } from "https://jslib.k6.io/k6-summary/0.0.1/index.js";

// The options configure the load test
export const options = {
  stages: [
    { duration: '30s', target: 20 },  // Ramp-up to 20 users
    { duration: '1m', target: 20 },   // Maintain 20 users
    { duration: '30s', target: 0 },   // Ramp-down
  ],
  thresholds: {
    http_req_failed: ['rate<0.05'], // Allow up to 5% failures (due to heavy load/DB locks)
  },
};

const baseUrl = `${__ENV.API_URL || 'http://localhost:5034'}/api/students`;

// setup() runs ONCE before the test starts
export function setup() {
  console.log('Seeding 10,000 records...');
  // Seed the DB with 10k records. Increase timeout as this might take a moment.
  const seedRes = http.post(`${baseUrl}/seed?count=10000`, null, { timeout: '60s' });
  check(seedRes, { 'Db seeded successfully': (r) => r.status === 200 });

  // Fetch top students to find a valid ID to use for PUT/DELETE
  const getRes = http.get(`${baseUrl}/top/10`);
  let sampleId = 1; 
  if (getRes.status === 200) {
      let data = JSON.parse(getRes.body);
      if (data.length > 0) {
          sampleId = data[0].id;
      }
  }
  return { sampleId: sampleId };
}

// default function runs for every virtual user
export default function (data) {
  // --- 1. GET ALL ---
  // Caution: fetching 10,000 records every time will generate huge bandwidth! 
  // It is an excellent stress test for serialization & bandwidth.
  let resAll = http.get(baseUrl);
  check(resAll, { 'GET all status is 200': (r) => r.status === 200 });
  
  // --- 2. GET TOP ---
  let resTop = http.get(`${baseUrl}/top/50`);
  check(resTop, { 'GET top status is 200': (r) => r.status === 200 });

  // --- 3. GET BY ID ---
  let resGetId = http.get(`${baseUrl}/${data.sampleId}`);
  check(resGetId, { 'GET by id status is 200/404': (r) => r.status === 200 || r.status === 404 });

  // --- 4. POST ---
  const payload = JSON.stringify({
    fullName: `Load User ${Math.random()}`,
    email: `load_${Math.random()}@test.com`,
    enrollmentDate: new Date().toISOString()
  });
  let resPost = http.post(baseUrl, payload, { headers: { 'Content-Type': 'application/json' } });
  check(resPost, { 'POST status is 201': (r) => r.status === 201 });
  
  // --- 5. PUT and DELETE ---
  if (resPost.status === 201) {
    const newStudent = JSON.parse(resPost.body);
    const newId = newStudent.id;
    
    // PUT (Update the recently created user)
    newStudent.fullName = newStudent.fullName + " Updated";
    let resPut = http.put(`${baseUrl}/${newId}`, JSON.stringify(newStudent), { headers: { 'Content-Type': 'application/json' } });
    check(resPut, { 'PUT status is 204': (r) => r.status === 204 });
    
    // DELETE (Delete the recently created user)
    let resDelete = http.del(`${baseUrl}/${newId}`);
    check(resDelete, { 'DELETE status is 204': (r) => r.status === 204 });
  }

  // Sleep between iterations to simulate real user wait time
  sleep(1);
}

export function handleSummary(data) {
  return {
    "/scripts/k6-report.html": htmlReport(data),
    stdout: textSummary(data, { indent: " ", enableColors: true }),
  };
}
