/**
 * A trainer photo's address on the site: an `img` sends no token, so it asks none, and answers only
 * for someone who is a trainer now. An id never gets other bytes, so the phone keeps the photo.
 * `small` (480 px) for lists, `large` (1600 px) for the trainer's page.
 */
export function trainerPhotoUrl(photoId: string, size: "small" | "large"): string {
  return `/api/site/coaching/trainers/photos/${photoId}/${size}`;
}
