/** Mirrors `SkyRoute.Api.Contracts.AirportResponse`: an airport that can be used as origin or destination. */
export interface AirportResponse {
  /** IATA code, for example "EZE". This is the value searches use. */
  readonly code: string;
  /** Name of the airport. */
  readonly name: string;
  /** City the airport serves. */
  readonly city: string;
  /** ISO 3166-1 alpha-2 country code, for example "AR". */
  readonly countryCode: string;
  /** Country name, for display. */
  readonly countryName: string;
}
