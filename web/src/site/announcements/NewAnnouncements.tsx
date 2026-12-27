import { AnnouncementCard } from "./AnnouncementCard";
import { shownOnHome, useMyAnnouncements } from "./api";

/**
 * The new announcements themselves on the member's home (asked by the developer, 1405/10/06), each until
 * its «دیدم», when the next one takes its place. The bell above counts those that wait. Nothing shows
 * while they load, when all is seen, or when they cannot be read.
 */
export function NewAnnouncements() {
  const announcements = useMyAnnouncements();

  return shownOnHome(announcements.data).map((announcement) => (
    <AnnouncementCard key={announcement.id} announcement={announcement} />
  ));
}
