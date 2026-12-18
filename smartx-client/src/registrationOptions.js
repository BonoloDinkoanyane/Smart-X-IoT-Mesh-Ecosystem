// shared by the registration form and App, so both agree on the options and on the empty form
export const CATEGORY_OPTIONS = [
  { label: "Environmental", value: 0 },
  { label: "Power Consumption", value: 1 },
  { label: "Actuator", value: 2 },
];

export const LOCATION_OPTIONS = [
  "Facility A/Zone 1/Sub-Zone A",
  "Facility A/Zone 1/Sub-Zone B",
  "Facility A/Zone 2/Sub-Zone C",
];

export const EMPTY_REGISTRATION_DRAFT = {
  deviceId: "",
  location: LOCATION_OPTIONS[0],
  category: CATEGORY_OPTIONS[0].value,
};