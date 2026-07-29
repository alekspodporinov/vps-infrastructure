FROM rabbitmq:4.2-management

ARG DELAYED_EXCHANGE_VERSION=4.2.0

ADD https://github.com/rabbitmq/rabbitmq-delayed-message-exchange/releases/download/v${DELAYED_EXCHANGE_VERSION}/rabbitmq_delayed_message_exchange-${DELAYED_EXCHANGE_VERSION}.ez \
    /opt/rabbitmq/plugins/

RUN chmod 644 /opt/rabbitmq/plugins/rabbitmq_delayed_message_exchange-${DELAYED_EXCHANGE_VERSION}.ez \
    && rabbitmq-plugins enable --offline rabbitmq_management rabbitmq_delayed_message_exchange
