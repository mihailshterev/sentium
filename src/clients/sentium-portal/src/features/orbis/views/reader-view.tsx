import { useCallback, useEffect, useRef, useState } from "react";
import { Link, useLocation, useNavigate, useParams } from "react-router";
import { ArrowLeft, BotMessageSquare } from "lucide-react";
import { Button, buttonClass } from "@/shared/ui/button";
import { Page } from "@/shared/ui/page";
import { articleContentUrl, articleFromContentPath, readerPath } from "@/features/orbis/api/orbis.service";
import { useLibraryAvailable } from "@/features/orbis/hooks/useOrbis";
import { LibraryUnavailable } from "../components/library-unavailable";
import styles from "../orbis.module.css";

/**
 * One library article in a sandboxed, same-origin frame over the kiwix proxy (scripts off, by the proxy's policy and
 * the frame's sandbox). Links inside the article navigate the frame; the portal URL follows along with `replace`, so
 * the browser's history (which already records the frame's navigations) gets no duplicate entries.
 */
export function ReaderView() {
  const { book = "", "*": path = "" } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const frame = useRef<HTMLIFrameElement>(null);
  const [title, setTitle] = useState("");
  const { data: status, available } = useLibraryAvailable();

  const routeUrl = articleContentUrl(book, path);
  const [src, setSrc] = useState(routeUrl + location.hash);
  const frameUrl = useRef(routeUrl);

  // A route change that did not come from the frame (a search result, the browser's own back button) loads the article.
  useEffect(() => {
    if (routeUrl !== frameUrl.current) {
      frameUrl.current = routeUrl;
      setSrc(routeUrl + location.hash);
    }
  }, [routeUrl, location.hash]);

  const onLoad = useCallback(() => {
    const document = frame.current?.contentDocument;
    const current = frame.current?.contentWindow?.location;
    if (!document || !current) return;

    setTitle(document.title);
    const article = articleFromContentPath(current.pathname);
    if (article) {
      frameUrl.current = articleContentUrl(article.book, article.path);
      navigate(readerPath(article.book, article.path), { replace: true });
    }
  }, [navigate]);

  const ask = () => {
    const draft = `About the offline library article "${title || path}" (book: ${book}, article: ${path}): `;
    navigate("/assistant", { state: { draft } });
  };

  return (
    <Page
      title={title || "Library"}
      subtitle={book}
      width="full"
      scroll={false}
      leading={
        <Link to="/orbis" className={buttonClass({ variant: "ghost", iconOnly: true })} aria-label="Back to the library">
          <ArrowLeft size={16} />
        </Link>
      }
      actions={
        <Button icon={<BotMessageSquare />} onClick={ask} data-testid="orbis-ask">
          Ask the assistant
        </Button>
      }
    >
      {status && !available ? (
        <LibraryUnavailable status={status} />
      ) : (
        <div className={styles.reader}>
          <iframe
            ref={frame}
            className={styles.readerFrame}
            src={src}
            title={title || "Library article"}
            sandbox="allow-same-origin"
            onLoad={onLoad}
            data-testid="orbis-reader-frame"
          />
        </div>
      )}
    </Page>
  );
}
