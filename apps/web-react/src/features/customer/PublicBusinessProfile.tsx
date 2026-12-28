import { useState } from "react";
import { Link, useParams } from "react-router-dom";
import {
  ArrowLeft,
  CheckCircle2,
  Clock3,
  MapPin,
  ShieldCheck,
  Store,
  Tags,
} from "lucide-react";
import { id } from "../../lib/api";
import {
  Badge,
  Button,
  Empty,
  ErrorBox,
  Heading,
  QueryState,
} from "../shared/ui";
import {
  membershipStatusText,
  type PublicBusinessProfile as Profile,
} from "../membership/contracts";
import {
  usePublicBusinessProfile,
  useRequestMembership,
} from "../membership/useCases";
import "./business-public-profile.css";

export function PublicBusinessProfile() {
  const business = useParams().businessId || "";
  const query = usePublicBusinessProfile(business);
  return (
    <section className="public-business-page">
      <Heading
        title="پروفایل کسب‌وکار"
        back="/customer/businesses"
        description="اطلاعات عمومی و وضعیت عضویت شما"
      />
      {/^[1-9][0-9]*$/.test(business) ? (
        <QueryState query={query}>
          {(profile) => <ProfileContent key={profile.id} profile={profile} />}
        </QueryState>
      ) : (
        <Empty>کسب‌وکار یافت نشد.</Empty>
      )}
    </section>
  );
}
function ProfileContent({ profile: p }: { profile: Profile }) {
  const [consent, setConsent] = useState(false);
  const write = useRequestMembership();
  const state = p.membershipState;
  const status = membershipStatusText(p);
  return (
    <>
      <article className="public-business-hero">
        <div className="public-business-mark" aria-hidden="true">
          <Store size={32} />
          <span>{p.name.slice(0, 1)}</span>
        </div>
        <div>
          <small>پرتایم • کسب‌وکار</small>
          <h2>{p.name}</h2>
          <p>
            {p.city && (
              <span>
                <MapPin size={16} /> {p.city}
              </span>
            )}{" "}
            {p.categoryName && (
              <span>
                <Tags size={16} /> {p.categoryName}
              </span>
            )}
          </p>
        </div>
        <Badge
          tone={p.isMember ? "good" : state === "pending" ? "warn" : "neutral"}
        >
          {status}
        </Badge>
      </article>
      <section
        className="card public-business-membership"
        aria-labelledby="membership-heading"
      >
        <header>
          <ShieldCheck size={23} />
          <div>
            <h2 id="membership-heading">وضعیت عضویت</h2>
            <p>عضویت با رضایت مشتری و تأیید کسب‌وکار</p>
          </div>
        </header>
        {p.isMember ? (
          <>
            <div className="public-membership-state good">
              <CheckCircle2 size={20} />
              <span>شما عضو این کسب‌وکار هستید.</span>
            </div>
            <Link
              className="primary"
              to={`/customer/appointments?businessId=${id(p.id)}`}
            >
              گرفتن نوبت <ArrowLeft size={17} />
            </Link>
            <Link
              className="secondary"
              to={`/customer/details?business=${id(p.id)}`}
            >
              خدمات و سابقه مراجعه
            </Link>
          </>
        ) : state === "pending" ? (
          <>
            <div className="public-membership-state pending">
              <Clock3 size={20} />
              <div>
                <strong>{status}</strong>
                <p>
                  {p.direction === "customer"
                    ? "درخواست شما ثبت شده است. پس از تأیید کسب‌وکار امکان رزرو و مشاهده جزئیات فراهم می‌شود."
                    : "کسب‌وکار شما را دعوت کرده است. برای تصمیم‌گیری به درخواست‌های ارتباط بروید."}
                </p>
              </div>
            </div>
            <Link className="secondary" to="/customer/relationships">
              درخواست‌های عضویت
            </Link>
          </>
        ) : state === "rejected" || state === "revoked" ? (
          <div className="public-membership-state closed">
            <strong>{status}</strong>
            <p>این درخواست بسته شده و دسترسی عضو فعال نیست.</p>
          </div>
        ) : (
          <>
            <p className="muted">
              برای عضویت در این کسب‌وکار درخواست ارسال کنید. اطلاعات مربوط به
              خدمات تنها پس از تأیید کسب‌وکار و رضایت شما قابل دسترسی خواهد بود.
            </p>
            <label className="public-membership-consent">
              <input
                type="checkbox"
                checked={consent}
                onChange={(e) => setConsent(e.target.checked)}
              />
              <span>
                با عضویت و دسترسی کسب‌وکار به اطلاعات مرتبط با خدمات پس از تأیید
                درخواست موافقم.
              </span>
            </label>
            <Button
              disabled={!consent}
              busy={write.isPending}
              onClick={() =>
                write.mutate(p.id, { onSuccess: () => setConsent(false) })
              }
            >
              ارسال درخواست عضویت
            </Button>
          </>
        )}
        {write.isError && <ErrorBox error={write.error} />}
      </section>
      {!p.isMember && (
        <p className="public-business-privacy">
          <ShieldCheck size={16} /> جزئیات خدمات، نوبت‌ها و سوابق تنها برای
          اعضای تأییدشده نمایش داده می‌شود.
        </p>
      )}
    </>
  );
}
