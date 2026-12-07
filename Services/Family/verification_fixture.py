"""Local test mailbox. Deployment packages deliberately omit this module."""
if __package__:
    from .consent_mail import MailUnavailable
else:
    from consent_mail import MailUnavailable


class TestMailbox:
    configured = True

    def __init__(self, on_delivery=None):
        self.codes = {}
        self.receipts = []
        self.on_delivery = on_delivery

    def send_code(self, recipient, scope, code):
        if not self.configured:
            raise MailUnavailable()
        self.codes[recipient, scope] = code
        if self.on_delivery:
            self.on_delivery(recipient, scope, code)

    def send_receipt(self, recipient, scope, approved_at, url):
        if not self.configured:
            raise MailUnavailable()
        self.receipts.append((recipient, scope, approved_at, url))
