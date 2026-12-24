import { useNavigate } from "react-router";

import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";

import { sitePaths } from "../paths";
import type { MyTrainer, useRequestTrainer } from "./api";

/**
 * «انتخاب این مربی», on the list and on the trainer's own page. It asks nothing: a waiting request
 * can be taken back with «لغو». The trainer now and the one already asked are marked instead, since
 * pressing the same trainer again makes no second request. The page holds the request, to show its
 * error in one place.
 */
export function PickTrainer({
  trainerId,
  myTrainer,
  request,
  className,
}: {
  trainerId: string;
  myTrainer: MyTrainer;
  request: ReturnType<typeof useRequestTrainer>;
  className?: string;
}) {
  const navigate = useNavigate();

  if (trainerId === myTrainer.trainer?.trainerId) {
    return <Badge variant="success">مربی شما</Badge>;
  }
  if (trainerId === myTrainer.request?.trainerId) {
    return <Badge variant="warning">در انتظار پاسخ</Badge>;
  }

  return (
    <Button
      size="sm"
      className={className}
      disabled={request.isPending}
      onClick={() => request.mutate(trainerId, { onSuccess: () => void navigate(sitePaths.home) })}
    >
      انتخاب این مربی
    </Button>
  );
}
